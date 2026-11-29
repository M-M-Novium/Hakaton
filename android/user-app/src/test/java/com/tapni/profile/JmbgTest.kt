package com.tapni.profile

import com.tapni.catalog.ProfileCatalog
import com.tapni.process.ProcessFields
import com.tapni.process.ProcessForm
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File

// All JMBGs here are made up; their control digits are computed for the test.
class JmbgTest {
    private val catalog = ProfileCatalog.parseSpecs(File(System.getProperty("tapni.catalog.source")!!).readText())

    @Test fun `date of birth and sex come from a JMBG with a matching control digit`() {
        assertEquals(Jmbg.Info("1990-01-01", "male"), Jmbg.parse("0101990710008"))
        assertEquals(Jmbg.Info("2002-05-15", "female"), Jmbg.parse("1505002715005"))
        // 29 February of a leap year; the weighted sum gives 11, so the control digit is 0
        assertEquals(Jmbg.Info("2000-02-29", "female"), Jmbg.parse("2902000715000"))
    }

    @Test fun `nothing is derived from a number that is not a valid JMBG`() {
        listOf(
            "0101990710006", // wrong control digit
            "3102990710005", // control digit matches, but 31 February does not exist
            "010199071000", // 12 digits
            "01019907100a8",
        ).forEach { assertNull(it, Jmbg.parse(it)) }
        assertTrue(Jmbg.derivedValues("0101990710006").isEmpty())
    }

    @Test fun `a date of birth after today is not accepted`() {
        assertEquals("2026-01-01", Jmbg.parse("0101026710007", today = "2026-11-29")?.dateOfBirth)
        assertNull(Jmbg.parse("0112026710009", today = "2026-11-29"))
    }

    @Test fun `saving a JMBG fills empty date of birth and sex, and never overwrites`() {
        val store = MemoryStore()
        val profile = Profile(store, catalog, clock = { 4_102_444_800_000L }) // 2100-01-01

        val outcome = profile.saveAndDerive(catalog.getValue(Jmbg.KEY), FieldValue.Text("1505002715005"))

        assertNull(outcome.refused)
        assertEquals(setOf(Jmbg.DATE_OF_BIRTH, Jmbg.SEX), outcome.derived.toSet())
        assertEquals(FieldValue.Text("2002-05-15"), profile.get(Jmbg.DATE_OF_BIRTH))
        assertEquals(FieldValue.Text("female"), profile.get(Jmbg.SEX))

        profile.save(Jmbg.DATE_OF_BIRTH, FieldValue.Text("2002-05-16"))
        val again = profile.saveAndDerive(catalog.getValue(Jmbg.KEY), FieldValue.Text("0101990710008"))
        assertTrue(again.derived.isEmpty())
        assertEquals(FieldValue.Text("2002-05-16"), profile.get(Jmbg.DATE_OF_BIRTH))
        assertEquals(FieldValue.Text("female"), profile.get(Jmbg.SEX))
    }

    @Test fun `a JMBG typed in a process form fills its empty date of birth`() {
        val form = ProcessForm(ProcessFields.parse(File("../../contracts/examples/process-fields.json").readText()), catalog)
        val drafts = form.initialDrafts(emptyMap()) + (Jmbg.KEY to FieldDraft.Typed("0101990710008"))

        val derived = form.derivedFromJmbg(drafts)

        assertEquals(mapOf(Jmbg.DATE_OF_BIRTH to FieldDraft.Typed("01.01.1990")), derived)
        val typed = drafts + (Jmbg.DATE_OF_BIRTH to FieldDraft.Typed("02.01.1990"))
        assertTrue("what the user typed stays", form.derivedFromJmbg(typed).isEmpty())
    }

    private class MemoryStore : ProfileStore {
        private val rows = linkedMapOf<String, String>()
        override fun get(key: String) = rows[key]
        override fun put(key: String, valueJson: String, updatedAtMillis: Long) {
            rows[key] = valueJson
        }
        override fun delete(key: String) {
            rows.remove(key)
        }
        override fun all(): Map<String, String> = rows
        override fun clear() = rows.clear()
    }
}
