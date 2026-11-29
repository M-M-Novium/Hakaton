package com.tapni.terminal

import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import org.json.JSONException
import org.json.JSONObject
import java.io.IOException
import java.util.concurrent.TimeUnit

/** The server's verdict on one submission (contracts/terminal-api.md, `POST /api/terminal/submissions`). */
sealed interface SendResult {
    data class Accepted(val duplicate: Boolean) : SendResult
    data class Rejected(val reason: Rejection) : SendResult

    /** `401`: the desk key is wrong; the submission waits until the settings are fixed. */
    data object NotConfigured : SendResult

    /** No verdict (network, timeout, 5xx, unknown answer); the same body is sent again later. */
    data object Unavailable : SendResult
}

enum class Rejection {
    /** `400 invalid_request` */
    Unreadable,

    /** `404 process_not_found` */
    ProcessNotHere,

    /** `409 submission_closed` */
    AlreadyProcessed,

    /** `422 invalid_submission`; the clerk sees which fields, the terminal does not. */
    InvalidSubmission,
}

class SubmissionClient(
    private val http: OkHttpClient = OkHttpClient.Builder()
        .callTimeout(10, TimeUnit.SECONDS)
        .build(),
) {
    /** Sends [json] exactly as read from the phone. Never logs it. */
    fun send(settings: TerminalSettings, json: String): SendResult {
        val base = TerminalIdentityClient.normalizeServerUrl(settings.serverUrl)
        val request = Request.Builder()
            .url("$base/api/terminal/submissions")
            .header("X-Desk-Key", settings.deskKey)
            .post(json.toByteArray(Charsets.UTF_8).toRequestBody(jsonType))
            .build()
        return try {
            http.newCall(request).execute().use { response ->
                when (response.code) {
                    200 -> SendResult.Accepted(duplicate = bodyOf(response.body?.string()).optBoolean("duplicate", false))
                    401 -> SendResult.NotConfigured
                    // Decided by `code`, not the status alone: a 404 from a wrong address must not drop the submission.
                    else -> rejectionFor(bodyOf(response.body?.string()).optString("code"))
                        ?.let(SendResult::Rejected)
                        ?: SendResult.Unavailable
                }
            }
        } catch (_: IOException) {
            SendResult.Unavailable
        }
    }

    private fun bodyOf(text: String?): JSONObject = try {
        JSONObject(text.orEmpty())
    } catch (_: JSONException) {
        JSONObject()
    }

    private fun rejectionFor(code: String): Rejection? = when (code) {
        "invalid_request" -> Rejection.Unreadable
        "process_not_found" -> Rejection.ProcessNotHere
        "submission_closed" -> Rejection.AlreadyProcessed
        "invalid_submission" -> Rejection.InvalidSubmission
        else -> null
    }

    private companion object {
        val jsonType = "application/json; charset=utf-8".toMediaType()
    }
}
