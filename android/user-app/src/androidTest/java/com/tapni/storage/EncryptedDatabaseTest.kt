package com.tapni.storage

import android.database.sqlite.SQLiteDatabase
import androidx.room.Room
import androidx.room.RoomDatabase
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import net.zetetic.database.sqlcipher.SupportOpenHelperFactory
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith

@RunWith(AndroidJUnit4::class)
class EncryptedDatabaseTest {
    @Test fun diagnosticDoesNotDeleteLiveDatabaseAndItRemainsWritable() {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val database = DatabaseProvider.get(context)
        val key = "diagnostic-regression-${java.util.UUID.randomUUID()}"
        try {
            database.profileDao().put(ProfileValue(key, "\"before\"", 1L))
            assertTrue(StorageDiagnostics.check(context))
            database.profileDao().put(ProfileValue(key, "\"after\"", 2L))
            assertEquals("\"after\"", database.profileDao().get(key)?.valueJson)
        } finally {
            database.profileDao().delete(key)
        }
    }

    @Test fun databaseReopensWithKeystoreKeyAndRejectsNoKeyAndWrongKey() {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val fileName = "encrypted-verification.db"
        context.deleteDatabase(fileName)
        System.loadLibrary("sqlcipher")

        val firstKey = AndroidDatabaseKeyVault(context).getOrCreate()
        val file = context.getDatabasePath(fileName)
        val marker = "private-marker-for-encryption-test"
        val original = Room.databaseBuilder(context, AppDatabase::class.java, fileName)
            .openHelperFactory(SupportOpenHelperFactory(firstKey))
            .setJournalMode(RoomDatabase.JournalMode.TRUNCATE)
            .build()
        try {
            original.profileDao().put(ProfileValue("test.marker", "\"$marker\"", 1L))
        } finally {
            original.close()
        }

        val secondKey = AndroidDatabaseKeyVault(context).getOrCreate()
        assertArrayEquals(firstKey, secondKey)
        val reopened = Room.databaseBuilder(context, AppDatabase::class.java, fileName)
            .openHelperFactory(SupportOpenHelperFactory(secondKey))
            .setJournalMode(RoomDatabase.JournalMode.TRUNCATE)
            .build()
        try {
            assertEquals("\"$marker\"", reopened.profileDao().get("test.marker")?.valueJson)
        } finally {
            reopened.close()
        }

        val rawBytes = file.readBytes()
        assertFalse(rawBytes.copyOfRange(0, minOf(16, rawBytes.size)).toString(Charsets.US_ASCII).startsWith("SQLite format 3"))
        assertFalse(rawBytes.toString(Charsets.ISO_8859_1).contains(marker))
        val copy = java.io.File.createTempFile("tapni-encryption-test-", ".db", context.cacheDir)
        try {
            file.copyTo(copy, overwrite = true)
            val withoutKeyFails = runCatching {
                SQLiteDatabase.openDatabase(copy.path, null, SQLiteDatabase.OPEN_READONLY).use { plain ->
                    plain.rawQuery("SELECT count(*) FROM profile_values", null).use { it.moveToFirst() }
                }
            }.isFailure
            assertTrue(withoutKeyFails)

            file.copyTo(copy, overwrite = true)
            val wrongKey = ByteArray(32) { 0x7f.toByte() }
            val wrong = Room.databaseBuilder(context, AppDatabase::class.java, copy.path)
                .openHelperFactory(SupportOpenHelperFactory(wrongKey))
                .build()
            try {
                assertTrue(runCatching { wrong.profileDao().get("test.marker") }.isFailure)
            } finally {
                wrong.close()
            }
        } finally {
            copy.delete()
            context.deleteDatabase(fileName)
        }
    }
}
