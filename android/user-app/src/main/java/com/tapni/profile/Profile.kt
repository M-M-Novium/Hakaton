package com.tapni.profile

import com.tapni.storage.ProfileDao
import com.tapni.storage.ProfileValue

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

    fun save(spec: FieldSpec, value: FieldValue): Reason? {
        // A standard key always follows the catalog, whatever a process says about it.
        val rules = (catalog[spec.key] ?: spec).copy(required = false)
        FieldRules.check(rules, value)?.let { return it }
        store.put(spec.key, value.toJson(), clock())
        return null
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
