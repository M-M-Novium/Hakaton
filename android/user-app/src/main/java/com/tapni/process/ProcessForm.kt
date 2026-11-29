package com.tapni.process

import com.tapni.catalog.FieldSpecJson
import com.tapni.profile.DraftResult
import com.tapni.profile.FieldDraft
import com.tapni.profile.FieldDrafts
import com.tapni.profile.FieldRules
import com.tapni.profile.FieldSpec
import com.tapni.profile.FieldValue
import com.tapni.profile.Jmbg
import com.tapni.profile.Reason
import org.json.JSONObject
import java.io.IOException
import java.net.HttpURLConnection
import java.net.SocketTimeoutException
import java.net.URL
import java.net.URLDecoder
import java.util.UUID

/** What the QR code of a process says (contracts/phone-api.md, "QR kod procesa"). */
data class ProcessLink(val serverUrl: String, val processId: String)

object ProcessQr {
    private val uuid = Regex("^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$")

    /** Null for anything that is not a TapNi process code of version 1. */
    fun parse(text: String): ProcessLink? {
        val trimmed = text.trim()
        if (!trimmed.startsWith("tapni://process?")) return null
        val params = trimmed.substringAfter('?').split('&').mapNotNull { pair ->
            val name = pair.substringBefore('=', missingDelimiterValue = "")
            if (name.isEmpty()) null else name to URLDecoder.decode(pair.substringAfter('='), "UTF-8")
        }.toMap()
        if (params["v"] != "1") return null
        val server = params["u"]?.trimEnd('/')?.takeIf { it.startsWith("http://") || it.startsWith("https://") } ?: return null
        val process = params["p"]?.takeIf(uuid::matches) ?: return null
        return ProcessLink(server, process)
    }
}

/** A process as the public route returns it (contracts/schemas/process-fields.schema.json). */
data class ProcessFields(
    val processId: String,
    val institutionName: String,
    val processName: String,
    val fields: List<FieldSpec>,
    val json: String,
) {
    companion object {
        fun parse(json: String): ProcessFields {
            val root = JSONObject(json)
            val fields = root.getJSONArray("fields")
            return ProcessFields(
                processId = root.getString("process_id"),
                institutionName = root.getJSONObject("institution").getString("name"),
                processName = root.getString("name"),
                fields = (0 until fields.length()).map { index ->
                    val field = fields.getJSONObject(index)
                    FieldSpec(
                        key = field.getString("key"),
                        type = field.getString("type"),
                        label = field.getString("label"),
                        required = field.getBoolean("required"),
                        options = FieldSpecJson.options(field.optJSONArray("options")),
                        validation = FieldSpecJson.validation(field.optJSONObject("validation")),
                    )
                },
                json = json,
            )
        }
    }
}

sealed interface FetchResult {
    data class Loaded(val process: ProcessFields) : FetchResult
    data object NotFound : FetchResult
    data object Unavailable : FetchResult
}

/** `GET /api/public/processes/{id}` with a 10 s limit. Sends nothing about the user. */
object ProcessFetcher {
    private const val TIMEOUT_MS = 10_000

    fun fetch(link: ProcessLink): FetchResult {
        val connection = try {
            URL("${link.serverUrl}/api/public/processes/${link.processId}").openConnection() as HttpURLConnection
        } catch (_: IOException) {
            return FetchResult.Unavailable
        }
        return try {
            connection.connectTimeout = TIMEOUT_MS
            connection.readTimeout = TIMEOUT_MS
            connection.setRequestProperty("Accept", "application/json")
            when (connection.responseCode) {
                200 -> FetchResult.Loaded(ProcessFields.parse(connection.inputStream.bufferedReader(Charsets.UTF_8).use { it.readText() }))
                404 -> FetchResult.NotFound
                else -> FetchResult.Unavailable
            }
        } catch (_: SocketTimeoutException) {
            FetchResult.Unavailable
        } catch (_: IOException) {
            FetchResult.Unavailable
        } catch (_: org.json.JSONException) {
            FetchResult.Unavailable
        } finally {
            connection.disconnect()
        }
    }
}

/**
 * Filling one process from the profile (mvp-flow-a 8.2–8.3). Standard keys are checked with the catalog's rule, like
 * the server does; `custom.` keys with the rule in the field description.
 */
class ProcessForm(val process: ProcessFields, private val catalog: Map<String, FieldSpec>) {
    /** The field as the user fills it: the process decides label, required and options, the catalog the rule. */
    val fields: List<FieldSpec> = process.fields.map { field ->
        catalog[field.key]?.let { field.copy(validation = it.validation) } ?: field
    }

    fun isSupported(field: FieldSpec) = field.type in FieldRules.supportedTypes

    fun initialDrafts(profile: Map<String, FieldValue>): Map<String, FieldDraft> =
        fields.associate { it.key to FieldDrafts.fromValue(it, profile[it.key]?.takeIf { value -> FieldRules.check(it.copy(required = false), value) == null }) }

    /**
     * After the JMBG field changes: drafts for this form's date of birth and sex that follow from it, only for those
     * fields that are still empty (what the user typed or picked stays).
     */
    fun derivedFromJmbg(drafts: Map<String, FieldDraft>, today: String? = null): Map<String, FieldDraft> {
        val jmbg = (drafts[Jmbg.KEY] as? FieldDraft.Typed)?.text ?: return emptyMap()
        val derived = Jmbg.derivedValues(jmbg, today)
        return fields
            .filter { field ->
                val value = derived[field.key] ?: return@filter false
                FieldDrafts.toValue(field, drafts[field.key] ?: FieldDrafts.empty(field)) == DraftResult.Empty &&
                    FieldRules.check(field.copy(required = false), value) == null
            }
            .associate { it.key to FieldDrafts.fromValue(it, derived.getValue(it.key)) }
    }

    /** Values per key, or the reason a field is not acceptable yet. */
    fun evaluate(drafts: Map<String, FieldDraft>): Pair<Map<String, FieldValue>, Map<String, Reason>> {
        val values = mutableMapOf<String, FieldValue>()
        val problems = mutableMapOf<String, Reason>()
        fields.forEach { field ->
            if (!isSupported(field)) {
                if (field.required) problems[field.key] = Reason.Type
                return@forEach
            }
            when (val result = FieldDrafts.toValue(field, drafts[field.key] ?: FieldDrafts.empty(field))) {
                is DraftResult.Value -> values[field.key] = result.value
                is DraftResult.Invalid -> problems[field.key] = result.reason
                DraftResult.Empty -> if (field.required) problems[field.key] = Reason.Required
            }
        }
        return values to problems
    }

    /** The submission JSON: only requested fields that have a value, under a fresh `submission_id`. */
    fun submission(values: Map<String, FieldValue>, submissionId: UUID = UUID.randomUUID()): String {
        val requested = JSONObject()
        fields.forEach { field -> values[field.key]?.let { requested.put(field.key, it.toJsonValue()) } }
        return JSONObject()
            .put("v", 1)
            .put("submission_id", submissionId.toString())
            .put("process_id", process.processId)
            .put("values", requested)
            .toString()
    }

    /** Which confirmed values are new to the profile (saved without asking) and which differ (saved if the user agrees). */
    fun profileChanges(values: Map<String, FieldValue>, profile: Map<String, FieldValue>): ProfileChanges {
        val fresh = values.filterKeys { it !in profile }
        val changed = values.filter { (key, value) -> key in profile && profile[key] != value }
        return ProfileChanges(fresh, changed)
    }
}

data class ProfileChanges(val fresh: Map<String, FieldValue>, val changed: Map<String, FieldValue>)
