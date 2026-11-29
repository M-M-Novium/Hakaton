package com.tapni.prepared

import com.tapni.protocol.ReadyResponse
import com.tapni.protocol.ReadyResponseSlot
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import org.json.JSONObject
import java.util.UUID

/** A confirmed answer kept on the phone until a terminal takes it (TAPNI_SPEC.md, "Pripremljen odgovor"). */
data class PreparedResponse(
    val submissionId: UUID,
    val processId: String,
    val institutionName: String,
    val processName: String,
    /** Exact JSON handed to the terminal (contracts/schemas/submission.schema.json). */
    val payloadJson: String,
    /** Process fields as downloaded, so the response can be shown and edited offline. */
    val processFieldsJson: String,
    val createdAtMillis: Long,
)

/** What history keeps after a hand-over: which fields were sent, never their values. */
data class HistoryEntry(
    val submissionId: UUID,
    val institutionName: String,
    val processName: String,
    val submittedAtMillis: Long,
    val fieldKeys: List<String>,
)

interface PreparedResponseStore {
    /** Newest first. */
    fun all(): List<PreparedResponse>
    fun get(id: UUID): PreparedResponse?
    fun put(response: PreparedResponse)
    fun delete(id: UUID)
}

class PreparedResponses(private val store: PreparedResponseStore, private val clock: () -> Long = System::currentTimeMillis) {
    fun list(): List<PreparedResponse> = store.all()

    fun get(id: UUID): PreparedResponse? = store.get(id)

    fun add(response: PreparedResponse) = store.put(response)

    /**
     * Saves an edited answer under a new `submission_id` and drops the old one: the server treats a corrected answer
     * as a new submission (contracts/terminal-api.md, "Pravila").
     */
    fun replace(oldId: UUID, editedPayloadJson: String): PreparedResponse {
        val old = checkNotNull(store.get(oldId)) { "Prepared response $oldId does not exist" }
        val newId = UUID.randomUUID()
        val edited = old.copy(
            submissionId = newId,
            payloadJson = JSONObject(editedPayloadJson).put("submission_id", newId.toString()).toString(),
            createdAtMillis = clock(),
        )
        store.put(edited)
        store.delete(oldId)
        return edited
    }
}

sealed interface HandOverState {
    data object Idle : HandOverState
    data class Offering(val submissionId: UUID) : HandOverState
    data class Delivered(val submissionId: UUID) : HandOverState
}

/**
 * Backs the "Prisloni telefon" screen: while it is open exactly one prepared response sits in the HCE [slot]; leaving
 * the screen withdraws it. When a terminal acknowledges the response it moves from prepared to history.
 */
class HandOver(
    private val store: PreparedResponseStore,
    private val recordHistory: (HistoryEntry) -> Unit,
    private val slot: ReadyResponseSlot,
    private val clock: () -> Long = System::currentTimeMillis,
) {
    private val mutableState = MutableStateFlow<HandOverState>(HandOverState.Idle)
    val state: StateFlow<HandOverState> = mutableState.asStateFlow()

    init {
        slot.onDelivered = ::onDelivered
    }

    /** Offers [submissionId] to terminals; returns false when that response no longer exists. */
    fun open(submissionId: UUID): Boolean {
        val response = store.get(submissionId)
        if (response == null) {
            close()
            return false
        }
        slot.offer(ReadyResponse(response.submissionId, response.payloadJson))
        mutableState.value = HandOverState.Offering(response.submissionId)
        return true
    }

    /** Withdraws the offer; a finished hand-over stays [HandOverState.Delivered] so the screen can still say so. */
    fun close() {
        slot.withdraw()
        if (mutableState.value is HandOverState.Offering) mutableState.value = HandOverState.Idle
    }

    /** Back to idle after the user left a finished hand-over. */
    fun dismiss() {
        close()
        mutableState.value = HandOverState.Idle
    }

    fun delete(submissionId: UUID) {
        if (slot.current()?.submissionId == submissionId) close()
        store.delete(submissionId)
    }

    // Runs on the HCE worker thread after the terminal's ACK.
    private fun onDelivered(submissionId: UUID) {
        store.get(submissionId)?.let { response ->
            recordHistory(
                HistoryEntry(
                    submissionId = response.submissionId,
                    institutionName = response.institutionName,
                    processName = response.processName,
                    submittedAtMillis = clock(),
                    fieldKeys = fieldKeysOf(response.payloadJson),
                ),
            )
            store.delete(submissionId)
        }
        mutableState.value = HandOverState.Delivered(submissionId)
    }

    private fun fieldKeysOf(payloadJson: String): List<String> =
        JSONObject(payloadJson).optJSONObject("values")?.keys()?.asSequence()?.toList().orEmpty()
}
