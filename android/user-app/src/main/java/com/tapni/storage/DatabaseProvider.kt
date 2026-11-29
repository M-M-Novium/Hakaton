package com.tapni.storage

import android.content.Context
import androidx.room.Room
import androidx.room.RoomDatabase
import net.zetetic.database.sqlcipher.SupportOpenHelperFactory

object DatabaseProvider {
    const val NAME = "tapni.db"

    @Volatile private var instance: AppDatabase? = null

    fun get(context: Context): AppDatabase = instance ?: synchronized(this) {
        instance ?: create(context.applicationContext).also { instance = it }
    }

    private fun create(context: Context): AppDatabase {
        val passphrase = AndroidDatabaseKeyVault(context).getOrCreate()
        System.loadLibrary("sqlcipher")
        return Room.databaseBuilder(context, AppDatabase::class.java, NAME)
            .openHelperFactory(SupportOpenHelperFactory(passphrase))
            .setJournalMode(RoomDatabase.JournalMode.TRUNCATE)
            .build()
    }
}
