package com.tapni.profile

import androidx.room.Room
import androidx.room.RoomDatabase
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import com.tapni.catalog.ProfileCatalog
import com.tapni.storage.AndroidDatabaseKeyVault
import com.tapni.storage.AppDatabase
import net.zetetic.database.sqlcipher.SupportOpenHelperFactory
import org.junit.Assert.assertEquals
import org.junit.Test
import org.junit.runner.RunWith

/** mvp-flow-a 7.2: a saved profile value is still there after the encrypted database is closed and reopened. */
@RunWith(AndroidJUnit4::class)
class ProfilePersistenceTest {
    @Test fun savedValueSurvivesReopeningTheDatabase() {
        val context = InstrumentationRegistry.getInstrumentation().targetContext
        val fileName = "profile-persistence-test.db"
        context.deleteDatabase(fileName)
        System.loadLibrary("sqlcipher")
        val specs = ProfileCatalog.loadSpecs(context)
        fun open() = Room.databaseBuilder(context, AppDatabase::class.java, fileName)
            .openHelperFactory(SupportOpenHelperFactory(AndroidDatabaseKeyVault(context).getOrCreate()))
            .setJournalMode(RoomDatabase.JournalMode.TRUNCATE)
            .build()

        val first = open()
        try {
            assertEquals(null, Profile(RoomProfileStore(first.profileDao()), specs).save("personal.first_name", FieldValue.Text("Mila")))
        } finally {
            first.close()
        }

        val reopened = open()
        try {
            assertEquals(FieldValue.Text("Mila"), Profile(RoomProfileStore(reopened.profileDao()), specs).get("personal.first_name"))
        } finally {
            reopened.close()
            context.deleteDatabase(fileName)
        }
    }
}
