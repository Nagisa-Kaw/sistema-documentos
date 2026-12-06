import java.security.cert.CertificateFactory
import java.security.cert.X509Certificate
import java.security.MessageDigest
import java.net.URI
import java.util.Properties

plugins { id("com.android.application"); id("org.jetbrains.kotlin.plugin.compose") }
fun endpoint(property: String, production: Boolean = false): String {
    val value = providers.gradleProperty(property).orElse("").get().trim()
    if (value.isEmpty()) return ""
    val uri = URI(value)
    require(uri.scheme == "https" && !uri.host.isNullOrBlank() && uri.rawUserInfo == null && uri.rawQuery == null && uri.rawFragment == null && uri.rawPath in listOf("", "/") && (uri.port == -1 || uri.port in 1..65535)) { "$property requires an HTTPS origin without path or credentials." }
    if (production) require(uri.port in listOf(-1, 443) && uri.host.lowercase().contains('.') && !uri.host.matches(Regex("[0-9.]+")) && !uri.host.contains(':') && !uri.host.lowercase().endsWith(".localhost") && !uri.host.lowercase().endsWith(".local") && !uri.host.lowercase().endsWith(".invalid") && !uri.host.lowercase().endsWith(".test")) { "Production requires the verified institutional public DNS name on HTTPS port 443." }
    return uri.toASCIIString().trimEnd('/') + "/"
}
val productionEndpoint = endpoint("productionApiUrl", true)
val developmentEndpoint = endpoint("developmentApiUrl")
val qaEndpoint = endpoint("qaApiUrl")
// Release signing lives outside the repository: -PreleaseSigningFile=<path to a .properties file with
// storeFile, storePassword, keyAlias, keyPassword>. Without it the release APK stays unsigned.
val releaseSigning = providers.gradleProperty("releaseSigningFile").orNull?.let { path ->
    val source = file(path)
    require(source.isFile) { "releaseSigningFile not found: $path" }
    Properties().apply { source.inputStream().use { load(it) } }.also { values ->
        require(listOf("storeFile", "storePassword", "keyAlias", "keyPassword").all { !values.getProperty(it).isNullOrBlank() }) { "releaseSigningFile requires storeFile, storePassword, keyAlias and keyPassword." }
    }
}
val instrumentationVariant = providers.gradleProperty("instrumentationVariant").orElse("debug").get()
require(instrumentationVariant in listOf("debug", "qa"))
android {
    namespace = "org.sistemadocumentos.android"
    compileSdk { version = release(37) { minorApiLevel = 2 } }
    buildToolsVersion = "37.0.0"
    defaultConfig {
        applicationId = "org.sistemadocumentos.android"
        manifestPlaceholders["appLabel"] = "SistemaDocs"
        minSdk = 26
        targetSdk = 37
        versionCode = 3
        versionName = "2.0.1"
        testInstrumentationRunner = "org.sistemadocumentos.android.GuardedQaRunner"
    }
    buildFeatures { compose = true; buildConfig = true }
    testBuildType = instrumentationVariant
    if (releaseSigning != null) signingConfigs.create("release") {
        storeFile = file(releaseSigning.getProperty("storeFile"))
        storePassword = releaseSigning.getProperty("storePassword")
        keyAlias = releaseSigning.getProperty("keyAlias")
        keyPassword = releaseSigning.getProperty("keyPassword")
    }
    buildTypes {
        getByName("debug") {
            manifestPlaceholders["appLabel"] = "SistemaDocs Dev"
            buildConfigField("String", "API_ORIGIN", "\"$developmentEndpoint\"")
            buildConfigField("boolean", "TECHNICAL_SETTINGS", "true")
            buildConfigField("String", "ENVIRONMENT", "\"Desarrollo\"")
        }
        getByName("release") {
            buildConfigField("String", "API_ORIGIN", "\"$productionEndpoint\"")
            buildConfigField("boolean", "TECHNICAL_SETTINGS", "false")
            buildConfigField("String", "ENVIRONMENT", "\"Institucional\"")
            if (releaseSigning != null) signingConfig = signingConfigs.getByName("release")
        }
        create("qa") {
            initWith(getByName("debug"))
            matchingFallbacks += listOf("debug")
            applicationIdSuffix = ".qa"
            manifestPlaceholders["appLabel"] = "SistemaDocs QA"
            versionNameSuffix = "-qa"
            buildConfigField("String", "API_ORIGIN", "\"$qaEndpoint\"")
            buildConfigField("String", "ENVIRONMENT", "\"QA aislada\"")
        }
    }
    compileOptions { sourceCompatibility = JavaVersion.VERSION_17; targetCompatibility = JavaVersion.VERSION_17 }
    lint { abortOnError = true; checkReleaseBuilds = true }
    testOptions { unitTests.isReturnDefaultValues = true }
    sourceSets.getByName("test").kotlin.directories.add("src/qaGuard/kotlin")
    sourceSets.getByName("androidTest").kotlin.directories.add("src/qaGuard/kotlin")
}
// Opt-in public QA CA belongs only to the separate QA package; never a private key/PFX.
val qaCaFile = providers.gradleProperty("qaCaFile")
if (qaCaFile.isPresent) {
    val qaResources = layout.buildDirectory.dir("generated/qa-ca-res")
    val generateQaCa = tasks.register("generateQaCa") {
        inputs.file(qaCaFile); outputs.dir(qaResources)
        doLast {
            val certificate = file(qaCaFile.get())
            require(certificate.extension.lowercase() in listOf("cer", "pem")) { "QA requires only a public CA certificate." }
            certificate.inputStream().use { input -> require((CertificateFactory.getInstance("X.509").generateCertificate(input) as X509Certificate).basicConstraints >= 0) { "Not a CA certificate." } }
            val root = qaResources.get().asFile
            root.resolve("raw").mkdirs(); root.resolve("xml").mkdirs()
            certificate.copyTo(root.resolve("raw/sd_qa_ca.cer"), overwrite = true)
            root.resolve("xml/network_security_config.xml").writeText("""
                <network-security-config><base-config cleartextTrafficPermitted="false"><trust-anchors>
                <certificates src="system"/><certificates src="@raw/sd_qa_ca"/>
                </trust-anchors></base-config></network-security-config>
            """.trimIndent())
        }
    }
    android.sourceSets.getByName("qa").res.directories.add(qaResources.get().asFile.path)
    tasks.configureEach { if (name == "preQaBuild") dependsOn(generateQaCa) }
}
kotlin { compilerOptions { jvmTarget.set(org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17) } }
// Public signed QA proof only. Generated trust pin is absent by default; no runtime bypass flag.
val qaProofDir = providers.gradleProperty("qaProofDir")
val qaTrustSources = layout.buildDirectory.dir("generated/qa-trust/kotlin")
val generateQaTrust = tasks.register("generateQaTrust") {
    inputs.property("qaProofDir", qaProofDir.orElse(""))
    if (qaProofDir.isPresent) inputs.dir(qaProofDir)
    outputs.dir(qaTrustSources)
    doLast {
        val proof = qaProofDir.orNull?.let { file(it) }
        val pin = if (proof != null) {
            val certificate = proof.resolve("qa-root.cer")
            require(certificate.isFile && proof.resolve("qa-proof.json").isFile && proof.resolve("qa-proof.sig").isFile) { "Incomplete signed QA proof." }
            MessageDigest.getInstance("SHA-256").digest(certificate.readBytes()).joinToString("") { "%02X".format(it.toInt() and 255) }
        } else ""
        val target = qaTrustSources.get().asFile.resolve("org/sistemadocumentos/android/qa/QaTrustPin.kt")
        target.parentFile.mkdirs()
        target.writeText("package org.sistemadocumentos.android.qa\ninternal object QaTrustPin { const val SHA256 = \"$pin\" }\n")
    }
}
android.sourceSets.getByName("androidTest").kotlin.directories.add(qaTrustSources.get().asFile.path)
if (qaProofDir.isPresent) android.sourceSets.getByName("androidTest").assets.directories.add(qaProofDir.get())
tasks.configureEach { if (name == "pre${instrumentationVariant.replaceFirstChar { it.uppercase() }}AndroidTestBuild" || name == "compile${instrumentationVariant.replaceFirstChar { it.uppercase() }}AndroidTestKotlin") dependsOn(generateQaTrust) }
dependencies {
    constraints {
        implementation("com.google.guava:guava:33.7.2-android") {
            because("CVE-2026-102554: avoid unbounded allocation during collection deserialization")
        }
    }
    implementation(platform("androidx.compose:compose-bom:2026.09.00"))
    implementation("androidx.activity:activity-compose:1.13.0")
    implementation("androidx.compose.material3:material3")
    implementation("androidx.compose.ui:ui-tooling-preview")
    implementation("androidx.lifecycle:lifecycle-viewmodel-compose:2.11.0")
    implementation("androidx.lifecycle:lifecycle-runtime-compose:2.11.0")
    implementation("com.squareup.retrofit2:retrofit:3.0.0")
    implementation("com.squareup.retrofit2:converter-gson:3.0.0")
    implementation("com.google.code.gson:gson:2.13.2")
    implementation("com.squareup.okhttp3:okhttp:4.12.0")
    implementation("org.jetbrains.kotlinx:kotlinx-coroutines-android:1.10.2")
    implementation("androidx.camera:camera-camera2:1.6.2")
    implementation("androidx.camera:camera-lifecycle:1.6.2")
    implementation("androidx.camera:camera-view:1.6.2")
    implementation("com.google.zxing:core:3.5.3")
    debugImplementation("androidx.compose.ui:ui-tooling")
    debugImplementation("androidx.compose.ui:ui-test-manifest")
    testImplementation("junit:junit:4.13.2")
    testImplementation("com.squareup.okhttp3:mockwebserver:4.12.0")
    testImplementation("com.squareup.okhttp3:okhttp-tls:4.12.0")
    testImplementation("org.jetbrains.kotlinx:kotlinx-coroutines-test:1.10.2")
    androidTestImplementation(platform("androidx.compose:compose-bom:2026.09.00"))
    androidTestImplementation("androidx.compose.ui:ui-test-junit4")
    androidTestImplementation("androidx.test.ext:junit:1.3.0")
    androidTestImplementation("androidx.test:runner:1.7.0")
    androidTestImplementation("androidx.test:rules:1.7.0")
    androidTestImplementation("androidx.test.uiautomator:uiautomator:2.4.0")
}

// The unsigned preview may be built with no host. Activation requires an explicitly supplied origin.
tasks.register("verifyProductionReadiness") {
    doLast { require(productionEndpoint.isNotBlank()) { "Production is blocked: supply -PproductionApiUrl with the verified institutional HTTPS origin. Hosting, DNS, TLS and external API checks are required separately." } }
}
