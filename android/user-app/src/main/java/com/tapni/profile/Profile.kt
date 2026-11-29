package com.tapni.profile

import com.tapni.storage.ProfileDao
import com.tapni.storage.ProfileValue

/** [refused] is why the value was not saved; [derived] are keys filled from it (date of birth and sex from a JMBG). */
data class SaveOutcome(val refused: Reason?, val derived: List<String> = emptyList())

/** Profile values by key, as JSON in the submission shape. Lives only on the phone. */
interface ProfileStore {
    fun get(key: String): String?
    fun put(key: String, valueJson: String, updatedAtMillis: Long)
    fun delete(key: String)
    fun all(): Map<String, String>
    fun clear()
}

/**
 * The user's profile (mvp-flow-a 7.1): reads and writes values by key and stores only values that pass the same
 * rules the server applies. Standard keys use the catalog's rules; `custom.` keys need the process's field description.
 */
class Profile(
    private val store: ProfileStore,
    private val catalog: Map<String, FieldSpec>,
    private val clock: () -> Long = System::currentTimeMillis,
) {
    fun specFor(key: String): FieldSpec? = catalog[key]

    fun catalogSpecs(): Map<String, FieldSpec> = catalog

    fun get(key: String): FieldValue? = store.get(key)?.let(FieldValue::fromJson)

    fun all(): Map<String, FieldValue> = store.all().mapValues { FieldValue.fromJson(it.value) }

    /** Returns why the value was refused, or null once it is saved. */
    fun save(key: String, value: FieldValue): Reason? {
        val spec = catalog[key] ?: return Reason.NotInCatalog
        return save(spec, value)
    }

    fun save(spec: FieldSpec, value: FieldValue): Reason? = saveAndDerive(spec, value).refused

    /**
     * Saves the value; a valid JMBG also fills the date of birth and sex when the profile has none yet
     * ([SaveOutcome.derived] names those keys). Values the user already entered are never overwritten.
     */
    fun saveAndDerive(spec: FieldSpec, value: FieldValue): SaveOutcome {
        // A standard key always follows the catalog, whatever a process says about it.
        val rules = (catalog[spec.key] ?: spec).copy(required = false)
        FieldRules.check(rules, value)?.let { return SaveOutcome(it) }
        store.put(spec.key, value.toJson(), clock())
        return SaveOutcome(null, if (spec.key == Jmbg.KEY) fillFromJmbg(value) else emptyList())
    }

    private fun fillFromJmbg(value: FieldValue): List<String> {
        val jmbg = (value as? FieldValue.Text)?.text ?: return emptyList()
        return Jmbg.derivedValues(jmbg, today()).filter { (key, derived) ->
            val spec = catalog[key] ?: return@filter false
            store.get(key) == null && FieldRules.check(spec.copy(required = false), derived) == null
        }.onEach { (key, derived) -> store.put(key, derived.toJson(), clock()) }.keys.toList()
    }

    private fun today(): String {
        val calendar = java.util.Calendar.getInstance().apply { timeInMillis = clock() }
        return "%04d-%02d-%02d".format(
            calendar.get(java.util.Calendar.YEAR),
            calendar.get(java.util.Calendar.MONTH) + 1,
            calendar.get(java.util.Calendar.DAY_OF_MONTH),
        )
    }

    fun delete(key: String) = store.delete(key)

    fun clear() = store.clear()
}

class RoomProfileStore(private val dao: ProfileDao) : ProfileStore {
    override fun get(key: String): String? = dao.get(key)?.valueJson
    override fun put(key: String, valueJson: String, updatedAtMillis: Long) = dao.put(ProfileValue(key, valueJson, updatedAtMillis))
    override fun delete(key: String) = dao.delete(key)
    override fun all(): Map<String, String> = dao.all().associate { it.profileKey to it.valueJson }
    override fun clear() = dao.deleteAll()
}
