package com.tapni.profile

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class FieldRulesTest {
    private fun spec(
        type: String,
        key: String = "custom.fpn.polje",
        required: Boolean = false,
        options: List<String> = emptyList(),
        validation: ValidationRules? = null,
    ) = FieldSpec(key, type, "Polje", required, options.map { FieldOption(it, it.uppercase()) }, validation)

    private val jmbg = spec("text", key = "personal.jmbg", validation = ValidationRules(pattern = "^[0-9]{13}$", message = "JMBG mora da ima tačno 13 cifara."))

    // --- validation, same reasons as the server (contracts/phone-api.md, "Pravila verifikacije") ---

    @Test fun `jmbg needs exactly thirteen digits`() {
        assertNull(FieldRules.check(jmbg, FieldValue.Text("0101990710006")))
        assertEquals(Reason.Format, FieldRules.check(jmbg, FieldValue.Text("010199071000")))
        assertEquals(Reason.Format, FieldRules.check(jmbg, FieldValue.Text("01019907100061")))
        assertEquals(Reason.Format, FieldRules.check(jmbg, FieldValue.Text("010199071000a")))
    }

    @Test fun `email needs a name, an at sign and a dotted domain`() {
        val email = spec("email")
        assertNull(FieldRules.check(email, FieldValue.Text("mila@example.com")))
        listOf("mila", "mila@", "mila@example", "@example.com", "mi la@example.com", "mila@@example.com", "mila@example.").forEach {
            assertEquals(it, Reason.Format, FieldRules.check(email, FieldValue.Text(it)))
        }
    }

    @Test fun `date must have the ISO shape and exist`() {
        val date = spec("date")
        assertNull(FieldRules.check(date, FieldValue.Text("2002-05-15")))
        assertNull(FieldRules.check(date, FieldValue.Text("2024-02-29")))
        assertEquals(Reason.Format, FieldRules.check(date, FieldValue.Text("2023-02-29")))
        assertEquals(Reason.Format, FieldRules.check(date, FieldValue.Text("2002-13-01")))
        assertEquals(Reason.Format, FieldRules.check(date, FieldValue.Text("2002-04-31")))
        assertEquals(Reason.Type, FieldRules.check(date, FieldValue.Text("15.05.2002")))
        assertEquals(Reason.Type, FieldRules.check(date, FieldValue.Number(2002.0)))
    }

    @Test fun `choices must be among the offered options`() {
        val select = spec("select", options = listOf("male", "female"))
        val multi = spec("multiselect", options = listOf("email", "sms"))
        assertNull(FieldRules.check(select, FieldValue.Text("female")))
        assertEquals(Reason.Option, FieldRules.check(select, FieldValue.Text("other")))
        assertNull(FieldRules.check(multi, FieldValue.Choices(listOf("email", "sms"))))
        assertEquals(Reason.Option, FieldRules.check(multi, FieldValue.Choices(listOf("email", "fax"))))
        assertEquals(Reason.Type, FieldRules.check(multi, FieldValue.Text("email")))
    }

    @Test fun `length and range rules apply`() {
        val name = spec("text", validation = ValidationRules(minLength = 2, maxLength = 5))
        val grade = spec("number", validation = ValidationRules(min = 6.0, max = 10.0))
        assertEquals(Reason.Format, FieldRules.check(name, FieldValue.Text("A")))
        assertEquals(Reason.Format, FieldRules.check(name, FieldValue.Text("Aleksandra")))
        assertNull(FieldRules.check(name, FieldValue.Text("Mila")))
        assertNull(FieldRules.check(grade, FieldValue.Number(8.75)))
        assertEquals(Reason.Format, FieldRules.check(grade, FieldValue.Number(5.9)))
        assertEquals(Reason.Format, FieldRules.check(grade, FieldValue.Number(10.5)))
    }

    @Test fun `missing and empty values`() {
        assertEquals(Reason.Required, FieldRules.check(spec("text", required = true), null))
        assertNull(FieldRules.check(spec("text"), null))
        assertEquals(Reason.Required, FieldRules.check(spec("text", required = true), FieldValue.Text("")))
        assertEquals(Reason.Type, FieldRules.check(spec("text"), FieldValue.Text("")))
    }

    @Test fun `value kind must match the type`() {
        assertEquals(Reason.Type, FieldRules.check(spec("number"), FieldValue.Text("8")))
        assertEquals(Reason.Type, FieldRules.check(spec("boolean"), FieldValue.Text("true")))
        assertNull(FieldRules.check(spec("boolean"), FieldValue.Flag(false)))
        assertEquals(Reason.Type, FieldRules.check(spec("signature"), FieldValue.Text("x")))
    }

    // --- input drafts for each of the 10 MVP types ---

    @Test fun `text-like inputs keep the text and treat blank as no value`() {
        mapOf("text" to "Novi Sad", "textarea" to "Novi Sad", "email" to "mila@example.com", "tel" to "+381 64 123 4567").forEach { (type, sample) ->
            assertEquals(type, DraftResult.Value(FieldValue.Text(sample)), FieldDrafts.toValue(spec(type), FieldDraft.Typed("  $sample ")))
            assertEquals(type, DraftResult.Empty, FieldDrafts.toValue(spec(type), FieldDraft.Typed("   ")))
        }
    }

    @Test fun `textarea keeps inner line breaks`() {
        assertEquals(
            DraftResult.Value(FieldValue.Text("prvi red\ndrugi red")),
            FieldDrafts.toValue(spec("textarea"), FieldDraft.Typed("prvi red\ndrugi red\n")),
        )
    }

    @Test fun `number accepts a decimal comma or point`() {
        assertEquals(DraftResult.Value(FieldValue.Number(8.75)), FieldDrafts.toValue(spec("number"), FieldDraft.Typed("8,75")))
        assertEquals(DraftResult.Value(FieldValue.Number(8.75)), FieldDrafts.toValue(spec("number"), FieldDraft.Typed("8.75")))
        assertEquals(DraftResult.Invalid(Reason.Type), FieldDrafts.toValue(spec("number"), FieldDraft.Typed("osam")))
        assertEquals("8,75", (FieldDrafts.fromValue(spec("number"), FieldValue.Number(8.75)) as FieldDraft.Typed).text)
        assertEquals("9", (FieldDrafts.fromValue(spec("number"), FieldValue.Number(9.0)) as FieldDraft.Typed).text)
    }

    @Test fun `date is typed as DD_MM_YYYY and stored as YYYY-MM-DD`() {
        assertEquals(DraftResult.Value(FieldValue.Text("2002-05-15")), FieldDrafts.toValue(spec("date"), FieldDraft.Typed("15.05.2002")))
        assertEquals(DraftResult.Value(FieldValue.Text("2002-05-05")), FieldDrafts.toValue(spec("date"), FieldDraft.Typed("5.5.2002.")))
        assertEquals(DraftResult.Invalid(Reason.Format), FieldDrafts.toValue(spec("date"), FieldDraft.Typed("31.04.2002")))
        assertEquals(DraftResult.Invalid(Reason.Type), FieldDrafts.toValue(spec("date"), FieldDraft.Typed("15/05/2002")))
        assertEquals(FieldDraft.Typed("15.05.2002"), FieldDrafts.fromValue(spec("date"), FieldValue.Text("2002-05-15")))
    }

    @Test fun `select and radio hold one option`() {
        listOf("select", "radio").forEach { type ->
            val field = spec(type, options = listOf("a", "b"))
            assertEquals(type, DraftResult.Value(FieldValue.Text("b")), FieldDrafts.toValue(field, FieldDraft.Picked(setOf("b"))))
            assertEquals(type, DraftResult.Empty, FieldDrafts.toValue(field, FieldDraft.Picked(emptySet())))
        }
    }

    @Test fun `multiselect keeps the options in their offered order`() {
        val field = spec("multiselect", options = listOf("email", "sms", "post"))
        assertEquals(
            DraftResult.Value(FieldValue.Choices(listOf("email", "post"))),
            FieldDrafts.toValue(field, FieldDraft.Picked(setOf("post", "email"))),
        )
        assertEquals(DraftResult.Empty, FieldDrafts.toValue(field, FieldDraft.Picked(emptySet())))
    }

    @Test fun `boolean is yes, no or not answered`() {
        assertEquals(DraftResult.Value(FieldValue.Flag(true)), FieldDrafts.toValue(spec("boolean"), FieldDraft.Answered(true)))
        assertEquals(DraftResult.Value(FieldValue.Flag(false)), FieldDrafts.toValue(spec("boolean"), FieldDraft.Answered(false)))
        assertEquals(DraftResult.Empty, FieldDrafts.toValue(spec("boolean"), FieldDraft.Answered(null)))
    }

    @Test fun `draft results are checked against the field rules`() {
        assertEquals(DraftResult.Invalid(Reason.Format), FieldDrafts.toValue(jmbg, FieldDraft.Typed("123")))
        assertEquals(DraftResult.Invalid(Reason.Option), FieldDrafts.toValue(spec("radio", options = listOf("a")), FieldDraft.Picked(setOf("z"))))
    }

    @Test fun `values round-trip through JSON in the submission shape`() {
        val values = listOf(FieldValue.Text("Đurđa"), FieldValue.Number(8.75), FieldValue.Flag(true), FieldValue.Choices(listOf("email", "sms")))
        values.forEach { assertEquals(it, FieldValue.fromJson(it.toJson())) }
        assertEquals("[\"email\",\"sms\"]", FieldValue.Choices(listOf("email", "sms")).toJson())
        assertEquals("8.75", FieldValue.Number(8.75).toJson())
        assertEquals("9", FieldValue.Number(9.0).toJson())
    }

    @Test fun `messages use the catalog message for a broken pattern`() {
        assertEquals("JMBG mora da ima tačno 13 cifara.", FieldRules.message(jmbg, Reason.Format))
        assertEquals("Obavezno polje.", FieldRules.message(spec("text"), Reason.Required))
    }
}
