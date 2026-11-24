package org.sistemadocumentos.android.data.api

import okhttp3.ResponseBody
import org.sistemadocumentos.android.data.dto.*
import retrofit2.Response
import retrofit2.http.*

interface DocumentsApi {
    @GET("health/ready") suspend fun health(): Response<okhttp3.ResponseBody>
    @POST("api/mobile/auth/login") suspend fun login(@Body body: LoginRequest): Response<TokenResponse>
    @POST("api/mobile/auth/refresh") suspend fun refresh(@Body body: RefreshRequest): Response<TokenResponse>
    @GET("api/mobile/auth/me") suspend fun me(@Header("Authorization") auth: String): Response<Profile>
    @POST("api/mobile/auth/logout") suspend fun logout(@Header("Authorization") auth: String): Response<Unit>
    @POST("api/mobile/auth/cambiar-password") suspend fun password(@Header("Authorization") auth: String, @Body body: PasswordRequest): Response<Unit>
    @GET("api/estadisticas/dashboard") suspend fun dashboard(@Header("Authorization") auth: String, @QueryMap filter: Map<String, String>): Response<Dashboard>
    @GET("api/documentos/buscar") suspend fun search(@Header("Authorization") auth: String, @QueryMap filters: Map<String, String>): Response<SearchPage>
    @GET("api/documentos/{id}") suspend fun document(@Header("Authorization") auth: String, @Path("id") id: Long): Response<Document>
    @GET("api/documentos/{id}/firmas") suspend fun signatures(@Header("Authorization") auth: String, @Path("id") id: Long): Response<List<SignatureHistory>>
    @Streaming @GET("api/documentos/{id}/pdf") suspend fun pdf(@Header("Authorization") auth: String, @Path("id") id: Long): Response<ResponseBody>
    @GET("api/documentos/{id}/validacion") suspend fun qr(@Header("Authorization") auth: String, @Path("id") id: Long): Response<Unit>
    @GET("api/validacion/documentos/{token}") suspend fun validateQr(@Path("token") token: String): Response<Validation>
    @GET("api/validacion/codigos/{code}") suspend fun validateCode(@Path("code") code: String): Response<Validation>
    @GET("api/documentos/publicaciones") suspend fun publications(@Header("Authorization") auth: String): Response<List<Publication>>
    @POST("api/documentos/preparar") suspend fun prepare(@Header("Authorization") auth: String, @Body request: PrepareRequest): Response<Preparation>
    @POST("api/documentos/generar") suspend fun confirm(@Header("Authorization") auth: String, @Body request: ConfirmRequest): Response<Document>
    @POST("api/documentos/operaciones/{id}/reconciliar") suspend fun reconcile(@Header("Authorization") auth: String, @Path("id") id: String): Response<EmissionOperation>
    @GET("api/documentos/lotes") suspend fun lots(@Header("Authorization") auth: String): Response<List<Lot>>
    @GET("api/documentos/lotes/{id}/estado") suspend fun lot(@Header("Authorization") auth: String, @Path("id") id: String, @Query("pagina") page: Int): Response<Lot>
    @POST("api/documentos/lotes/{id}/{action}") suspend fun lotAction(@Header("Authorization") auth: String, @Path("id") id: String, @Path("action") action: String): Response<Lot>
    @GET("api/firmantes") suspend fun signers(@Header("Authorization") auth: String): Response<List<Signer>>
    @PUT("api/firmantes/{id}/estado") suspend fun signerState(@Header("Authorization") auth: String, @Path("id") id: Long, @Body body: SignerState): Response<Signer>
    @GET("api/firmantes/firmas/{id}/imagen") suspend fun signatureImage(@Header("Authorization") auth: String, @Path("id") id: Long, @Query("sello") seal: Boolean): Response<ResponseBody>
}
