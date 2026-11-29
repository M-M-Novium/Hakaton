package com.tapni.client

import android.content.Context
import android.util.AtomicFile
import com.tapni.storage.DatabaseProvider
import com.tapni.storage.NfcPendingExchange
import org.json.JSONObject
import java.io.File
import java.util.UUID

data class ClientRecord(val requestId: UUID, val requestText: String, val responseText: String?)

interface ClientStore {
    fun get(): ClientRecord?
    fun saveRequest(id: UUID, text: String)
    fun prepareResponse(id: UUID, text: String)
    fun clear(id: UUID)
}

/** Keeps the imported NFC exchange in SQLCipher instead of the old plaintext file. */
class ClientRepository(context: Context) : ClientStore {
    private val appContext = context.applicationContext
    private val dao by lazy { DatabaseProvider.get(appContext).nfcPendingExchangeDao() }
    private val legacyFile = AtomicFile(File(appContext.filesDir, "client-request.json"))
    private var migrationDone = false

    @Synchronized private fun migrateLegacyFile() {
        if (migrationDone) return
        val file = legacyFile.baseFile
        if (file.exists()) {
            val json = JSONObject(legacyFile.openRead().use { it.readBytes().toString(Charsets.UTF_8) })
            if (dao.get() == null) {
                dao.put(
                    NfcPendingExchange(
                        requestId = UUID.fromString(json.getString("requestId")).toString(),
                        requestText = json.getString("requestText"),
                        responseText = if (json.isNull("responseText")) null else json.getString("responseText")
                    )
                )
            }
            legacyFile.delete()
        }
        migrationDone = true
    }

    @Synchronized override fun get(): ClientRecord? {
        migrateLegacyFile()
        return dao.get()?.let {
            ClientRecord(UUID.fromString(it.requestId), it.requestText, it.responseText)
        }
    }

    @Synchronized override fun saveRequest(id: UUID, text: String) {
        val old = get()
        require(old == null || old.requestId == id) { "REQUEST_ALREADY_ACTIVE" }
        dao.put(NfcPendingExchange(requestId = id.toString(), requestText = text, responseText = null))
    }

    @Synchronized override fun prepareResponse(id: UUID, text: String) {
        val old = get() ?: throw IllegalStateException("NO_REQUEST")
        require(old.requestId == id)
        dao.put(NfcPendingExchange(requestId = id.toString(), requestText = old.requestText, responseText = text))
    }

    @Synchronized override fun clear(id: UUID) {
        migrateLegacyFile()
        dao.delete(id.toString())
    }
}
