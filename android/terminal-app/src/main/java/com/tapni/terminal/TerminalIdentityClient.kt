package com.tapni.terminal

import okhttp3.HttpUrl.Companion.toHttpUrlOrNull
import okhttp3.OkHttpClient
import okhttp3.Request
import org.json.JSONObject
import java.io.IOException
import java.util.concurrent.TimeUnit

data class TerminalSettings(val serverUrl: String, val deskKey: String)

sealed interface IdentityResult {
    data class Verified(val deskName: String, val institutionName: String) : IdentityResult
    data object InvalidKey : IdentityResult
    data object Unavailable : IdentityResult
}

class TerminalIdentityClient(
    private val http: OkHttpClient = OkHttpClient.Builder()
        .callTimeout(10, TimeUnit.SECONDS)
        .build()
) {
    fun check(settings: TerminalSettings): IdentityResult {
        val base = normalizeServerUrl(settings.serverUrl)
        val request = Request.Builder()
            .url("$base/api/terminal/me")
            .header("X-Desk-Key", settings.deskKey)
            .get()
            .build()
        return try {
            http.newCall(request).execute().use { response ->
                when (response.code) {
                    200 -> {
                        val body = response.body?.string() ?: return IdentityResult.Unavailable
                        val json = JSONObject(body)
                        IdentityResult.Verified(
                            json.getJSONObject("desk").getString("name"),
                            json.getJSONObject("institution").getString("name")
                        )
                    }
                    401 -> IdentityResult.InvalidKey
                    else -> IdentityResult.Unavailable
                }
            }
        } catch (_: IOException) {
            IdentityResult.Unavailable
        } catch (_: org.json.JSONException) {
            IdentityResult.Unavailable
        }
    }

    companion object {
        fun normalizeServerUrl(value: String): String {
            val url = value.trim().toHttpUrlOrNull()
                ?: throw IllegalArgumentException("Unesi ispravnu HTTP ili HTTPS adresu servera")
            require(url.encodedPath == "/" && url.query == null && url.fragment == null) {
                "Unesi osnovnu adresu servera bez dodatne putanje"
            }
            return url.toString().trimEnd('/')
        }
    }
}
