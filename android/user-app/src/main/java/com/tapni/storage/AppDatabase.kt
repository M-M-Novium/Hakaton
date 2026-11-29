package com.tapni.storage

import androidx.room.Dao
import androidx.room.Database
import androidx.room.Entity
import androidx.room.Insert
import androidx.room.OnConflictStrategy
import androidx.room.PrimaryKey
import androidx.room.Query
import androidx.room.RoomDatabase

@Entity(tableName = "profile_values")
data class ProfileValue(
    @PrimaryKey val profileKey: String,
    val valueJson: String,
    val updatedAtMillis: Long
)

@Entity(tableName = "prepared_submissions")
data class PreparedSubmission(
    @PrimaryKey val submissionId: String,
    val processId: String,
    val institutionName: String,
    val processName: String,
    val payloadJson: String,
    val processFieldsJson: String,
    val createdAtMillis: Long
)

@Entity(tableName = "submission_history")
data class SubmissionHistory(
    @PrimaryKey val submissionId: String,
    val institutionName: String,
    val processName: String,
    val submittedAtMillis: Long,
    val fieldKeysJson: String
)

/** Holds the imported NFC protocol's pending test exchange until its one-contact replacement. */
@Entity(tableName = "nfc_pending_exchange")
data class NfcPendingExchange(
    @PrimaryKey val slot: Int = 1,
    val requestId: String,
    val requestText: String,
    val responseText: String?
)

@Dao
interface ProfileDao {
    @Query("SELECT * FROM profile_values")
    fun all(): List<ProfileValue>

    @Query("DELETE FROM profile_values")
    fun deleteAll()

    @Query("SELECT * FROM profile_values WHERE profileKey = :key")
    fun get(key: String): ProfileValue?

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    fun put(value: ProfileValue)

    @Query("DELETE FROM profile_values WHERE profileKey = :key")
    fun delete(key: String)
}

@Dao
interface PreparedSubmissionDao {
    @Query("SELECT * FROM prepared_submissions ORDER BY createdAtMillis DESC")
    fun all(): List<PreparedSubmission>

    @Query("SELECT * FROM prepared_submissions WHERE submissionId = :id")
    fun get(id: String): PreparedSubmission?

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    fun put(value: PreparedSubmission)

    @Query("DELETE FROM prepared_submissions WHERE submissionId = :id")
    fun delete(id: String)
}

@Dao
interface SubmissionHistoryDao {
    @Query("SELECT * FROM submission_history ORDER BY submittedAtMillis DESC")
    fun all(): List<SubmissionHistory>

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    fun put(value: SubmissionHistory)
}

@Dao
interface NfcPendingExchangeDao {
    @Query("SELECT * FROM nfc_pending_exchange WHERE slot = 1")
    fun get(): NfcPendingExchange?

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    fun put(value: NfcPendingExchange)

    @Query("DELETE FROM nfc_pending_exchange WHERE slot = 1 AND requestId = :requestId")
    fun delete(requestId: String)
}

@Database(
    entities = [
        ProfileValue::class,
        PreparedSubmission::class,
        SubmissionHistory::class,
        NfcPendingExchange::class
    ],
    version = 1,
    exportSchema = true
)
abstract class AppDatabase : RoomDatabase() {
    abstract fun profileDao(): ProfileDao
    abstract fun preparedSubmissionDao(): PreparedSubmissionDao
    abstract fun submissionHistoryDao(): SubmissionHistoryDao
    abstract fun nfcPendingExchangeDao(): NfcPendingExchangeDao
}
