package com.tapni.process

import com.tapni.catalog.ProfileCatalog
import com.tapni.profile.FieldDraft
import com.tapni.profile.FieldValue
import com.tapni.profile.Reason
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File

class ProcessFormTest {
    private fun example(name: String) = File("../../contracts/examples/$name").readText()
    private val catalog = ProfileCatalog.parseSpecs(File(System.getProperty("tapni.catalog.source")!!).readText())
    private val form = ProcessForm(ProcessFields.parse(example("process-fields.json")), catalog)

    @Test fun `QR code of a process is read and a foreign code is refused`() {
        assertEquals(
            ProcessLink("http://192.168.1.20:8080", "0193f2a4-8a00-7c10-9e00-112233445566"),
            ProcessQr.parse(example("qr-payload.txt")),
        )
        listOf("https://example.com", "tapni://process?v=2&u=http%3A%2F%2Fx&p=0193f2a4-8a00-7c10-9e00-112233445566", "tapni://process?v=1&p=abc").forEach {
            assertNull(it, ProcessQr.parse(it))
        }
    }

    @Test fun `profile values fill the form and missing required fields are reported`() {
        val profile = mapOf(
            "personal.first_name" to FieldValue.Text("Đorđe"),
            "personal.jmbg" to FieldValue.Text("123"), // invalid in the profile: not offered
        )

        val (values, problems) = form.evaluate(form.initialDrafts(profile))

        assertEquals(FieldValue.Text("Đorđe"), values["personal.first_name"])
        assertEquals(Reason.Required, problems["personal.jmbg"])
        assertEquals(Reason.Required, problems["personal.last_name"])
    }

    @Test fun `the example submission passes and the response holds only requested keys`() {
        val example = JSONObject(example("submission.json")).getJSONObject("values")
        val profile = example.keys().asSequence().associateWith { FieldValue.fromJsonValue(example.get(it)) } +
            ("address.city" to FieldValue.Text("Beograd")) // in the profile, but not asked by the process

        val drafts = form.initialDrafts(profile) + ("personal.jmbg" to FieldDraft.Typed("abc"))
        assertEquals(Reason.Format, form.evaluate(drafts).second["personal.jmbg"])

        val (values, problems) = form.evaluate(form.initialDrafts(profile))
        assertTrue(problems.toString(), problems.isEmpty())
        val submission = JSONObject(form.submission(values))
        assertEquals(example.keys().asSequence().toSet(), submission.getJSONObject("values").keys().asSequence().toSet())
        assertEquals("0193f2a4-8a00-7c10-9e00-112233445566", submission.getString("process_id"))
    }

    @Test fun `new values are learned and changed values are separated for a question`() {
        val changes = form.profileChanges(
            values = mapOf("personal.first_name" to FieldValue.Text("Mila"), "contact.email" to FieldValue.Text("mila@example.com")),
            profile = mapOf("personal.first_name" to FieldValue.Text("Milica")),
        )

        assertEquals(setOf("contact.email"), changes.fresh.keys)
        assertEquals(setOf("personal.first_name"), changes.changed.keys)
    }
}
