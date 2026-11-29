package com.tapni.prepared

import android.content.Context
import com.tapni.nfc.HceSlot
import com.tapni.storage.DatabaseProvider
import com.tapni.storage.PreparedSubmission
import com.tapni.storage.PreparedSubmissionDao
import com.tapni.storage.SubmissionHistory
import org.json.JSONArray
import java.util.UUID

/** Prepared responses in the encrypted database. Room refuses the main thread, so call it from a background one. */
class RoomPreparedResponseStore(private val dao: PreparedSubmissionDao) : PreparedResponseStore {
    override fun all(): List<PreparedResponse> = dao.all().map(::toModel)

    override fun get(id: UUID): PreparedResponse? = dao.get(id.toString())?.let(::toModel)

    override fun put(response: PreparedResponse) = dao.put(
        PreparedSubmission(
            submissionId = response.submissionId.toString(),
            processId = response.processId,
            institutionName = response.institutionName,
            processName = response.processName,
            payloadJson = response.payloadJson,
            processFieldsJson = response.processFieldsJson,
            createdAtMillis = response.createdAtMillis,
        ),
    )

    override fun delete(id: UUID) = dao.delete(id.toString())

    private fun toModel(row: PreparedSubmission) = PreparedResponse(
        submissionId = UUID.fromString(row.submissionId),
        processId = row.processId,
        institutionName = row.institutionName,
        processName = row.processName,
        payloadJson = row.payloadJson,
        processFieldsJson = row.processFieldsJson,
        createdAtMillis = row.createdAtMillis,
    )
}

/** One set per process: the HCE service and the screens share the same slot and hand-over. */
object PreparedServices {
    @Volatile private var instance: Pair<PreparedResponses, HandOver>? = null

    fun responses(context: Context): PreparedResponses = get(context).first

    fun handOver(context: Context): HandOver = get(context).second

    private fun get(context: Context): Pair<PreparedResponses, HandOver> = instance ?: synchronized(this) {
        instance ?: create(context.applicationContext).also { instance = it }
    }

    private fun create(context: Context): Pair<PreparedResponses, HandOver> {
        val database = DatabaseProvider.get(context)
        val store = RoomPreparedResponseStore(database.preparedSubmissionDao())
        val historyDao = database.submissionHistoryDao()
        val handOver = HandOver(store, { entry ->
            historyDao.put(
                SubmissionHistory(
                    submissionId = entry.submissionId.toString(),
                    institutionName = entry.institutionName,
                    processName = entry.processName,
                    submittedAtMillis = entry.submittedAtMillis,
                    fieldKeysJson = JSONArray(entry.fieldKeys).toString(),
                ),
            )
        }, HceSlot.slot)
        return PreparedResponses(store) to handOver
    }
}
