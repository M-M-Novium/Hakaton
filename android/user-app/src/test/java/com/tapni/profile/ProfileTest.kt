package com.tapni.profile

import com.tapni.catalog.ProfileCatalog
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File

class ProfileTest {
    private val catalog = ProfileCatalog.parseSpecs(File(System.getProperty("tapni.catalog.source")!!).readText())
    private val store = MemoryProfileStore()
    private val profile = Profile(store, catalog, clock = { 42L })

    @Test fun `catalog specs carry the validation and options from catalog files`() {
        assertEquals("^[0-9]{13}$", catalog.getValue("personal.jmbg").validation?.pattern)
        assertEquals(listOf("male", "female"), catalog.getValue("personal.sex").options.map { it.value })
        assertEquals("date", catalog.getValue("personal.date_of_birth").type)
    }

    @Test fun `valid value is stored by key and read back`() {
        assertNull(profile.save("personal.jmbg", FieldValue.Text("0101990710006")))

        assertEquals(FieldValue.Text("0101990710006"), profile.get("personal.jmbg"))
        assertEquals(42L, store.rows.getValue("personal.jmbg").second)
    }

    @Test fun `invalid value is refused and nothing is written`() {
        assertEquals(Reason.Format, profile.save("personal.jmbg", FieldValue.Text("123")))
        assertEquals(Reason.Option, profile.save("personal.sex", FieldValue.Text("other")))
        assertTrue(store.rows.isEmpty())
    }

    @Test fun `key outside the catalog needs a field description from a process`() {
        val custom = FieldSpec("custom.fpn.broj_indeksa", "text", "Broj indeksa", required = false)

        assertEquals(Reason.NotInCatalog, profile.save("custom.fpn.broj_indeksa", FieldValue.Text("2020/123")))
        assertNull(profile.save(custom, FieldValue.Text("2020/123")))
        assertEquals(FieldValue.Text("2020/123"), profile.get("custom.fpn.broj_indeksa"))
    }

    @Test fun `delete and clear remove values`() {
        profile.save("personal.first_name", FieldValue.Text("Mila"))
        profile.save("contact.email", FieldValue.Text("mila@example.com"))

        profile.delete("personal.first_name")
        assertEquals(setOf("contact.email"), profile.all().keys)

        profile.clear()
        assertTrue(profile.all().isEmpty())
    }

    private class MemoryProfileStore : ProfileStore {
        val rows = linkedMapOf<String, Pair<String, Long>>()
        override fun get(key: String) = rows[key]?.first
        override fun put(key: String, valueJson: String, updatedAtMillis: Long) {
            rows[key] = valueJson to updatedAtMillis
        }
        override fun delete(key: String) {
            rows.remove(key)
        }
        override fun all() = rows.mapValues { it.value.first }
        override fun clear() = rows.clear()
    }
}
