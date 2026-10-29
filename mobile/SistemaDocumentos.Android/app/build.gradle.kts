import java.security.cert.CertificateFactory
import java.security.cert.X509Certificate
import java.security.MessageDigest
import java.util.Properties

plugins { id("com.android.application"); id("org.jetbrains.kotlin.plugin.compose") }
android {
    namespace = "org.sistemadocumentos.android"
    compileSdk { version = release(37) { minorApiLevel = 2 } }
    buildToolsVersion = "37.0.0"
    defaultConfig {
        applicationId = "org.sistemadocumentos.android"
        minSdk = 26
        targetSdk = 37
        versionCode = 1
        versionName = "0.1.0"
        testInstrumentationRunner = "org.sistemadocumentos.android.GuardedQaRunner"
    }
    buildFeatures { compose = true }
    compileOptions { sourceCompatibility = JavaVersion.VERSION_17; targetCompatibility = JavaVersion.VERSION_17 }
    lint { abortOnError = true; checkReleaseBuilds = true }
    testOptions { unitTests.isReturnDefaultValues = true }
    sourceSets.getByName("test").kotlin.directories.add("src/qaGuard/kotlin")
    sourceSets.getByName("androidTest").kotlin.directories.add("src/qaGuard/kotlin")
}
// Opt-in public QA CA, generated only into ignored debug build resources; never a private key/PFX.
// Optional workstation setting lives in ignored local.properties, not a tracked machine path.
val localQaCaFile = providers.provider {
    rootProject.file("local.properties").takeIf { it.exists() }?.inputStream()?.use { input ->
        Properties().apply { load(input) }.getProperty("qa.ca.file")?.takeIf { it.isNotBlank() }
    }
}
val qaCaFile = providers.gradleProperty("qaCaFile").orElse(localQaCaFile)
if (qaCaFile.isPresent) {
    val qaResources = layout.buildDirectory.dir("generated/qa-res")
    val generateQaCa = tasks.register("generateQaCa") {
        inputs.file(qaCaFile); outputs.dir(qaResources)
        doLast {
            val certificate = file(qaCaFile.get())
            require(certificate.extension.lowercase() in listOf("cer", "pem")) { "QA requires only a public CA certificate." }
            certificate.inputStream().use { input -> require((CertificateFactory.getInstance("X.509").generateCertificate(input) as X509Certificate).basicConstraints >= 0) { "Not a CA certificate." } }
            val root = qaResources.get().asFile
            root.resolve("raw").mkdirs(); root.resolve("xml").mkdirs()
            certificate.copyTo(root.resolve("raw/sd_qa_ca.${certificate.extension}"), overwrite = true)
            root.resolve("xml/network_security_config.xml").writeText("""
                <network-security-config><base-config cleartextTrafficPermitted="false"><trust-anchors>
                <certificates src="system"/><certificates src="@raw/sd_qa_ca"/>
                </trust-anchors></base-config></network-security-config>
            """.trimIndent())
        }
    }
    android.sourceSets.getByName("debug").res.directories.add(qaResources.get().asFile.path)
    tasks.configureEach { if (name == "preDebugBuild") dependsOn(generateQaCa) }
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
tasks.configureEach { if (name == "preDebugAndroidTestBuild" || name == "compileDebugAndroidTestKotlin") dependsOn(generateQaTrust) }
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
