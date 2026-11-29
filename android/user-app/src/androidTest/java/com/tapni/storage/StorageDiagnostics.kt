package com.tapni.storage

import android.content.Context
import android.database.sqlite.SQLiteDatabase

/** Manual check exposed only by the debug UI; it never displays or logs the passphrase. */
object StorageDiagnostics {
    fun check(context: Context): Boolean {
        val appContext = context.applicationContext
        val first = AndroidDatabaseKeyVault(appContext).getOrCreate()
        val second = AndroidDatabaseKeyVault(appContext).getOrCreate()
        val sameKey = first.contentEquals(second)
        first.fill(0)
        second.fill(0)

        DatabaseProvider.get(appContext).openHelper.writableDatabase
        val file = appContext.getDatabasePath(DatabaseProvider.NAME)
        val header = ByteArray(16)
        file.inputStream().use { input -> check(input.read(header) == header.size) }
        val plainHeader = header.toString(Charsets.US_ASCII).startsWith("SQLite format 3")
        // Android's default corruption handler may delete a file it cannot parse. Never give it
        // the live encrypted database: test a disposable copy instead.
        val copy = java.io.File.createTempFile("tapni-db-check-", ".db", appContext.cacheDir)
        val opensWithoutKey = try {
            file.copyTo(copy, overwrite = true)
            runCatching {
                SQLiteDatabase.openDatabase(copy.path, null, SQLiteDatabase.OPEN_READONLY).use { database ->
                    database.rawQuery("SELECT count(*) FROM profile_values", null).use { cursor ->
                        cursor.moveToFirst()
                    }
                }
            }.isSuccess
        } finally {
            copy.delete()
        }
        val probeKey = "__storage_check_${java.util.UUID.randomUUID()}"
        val dao = DatabaseProvider.get(appContext).profileDao()
        return try {
            dao.put(ProfileValue(probeKey, "\"probe\"", 0L))
            sameKey && !plainHeader && !opensWithoutKey && dao.get(probeKey)?.valueJson == "\"probe\""
        } finally {
            dao.delete(probeKey)
        }
    }
}
