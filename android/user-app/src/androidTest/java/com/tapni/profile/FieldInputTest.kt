package com.tapni.profile

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performTextInput
import androidx.test.ext.junit.runners.AndroidJUnit4
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** One test per MVP type: what the user types or taps ends up as the expected stored value. */
@RunWith(AndroidJUnit4::class)
class FieldInputTest {
    @get:Rule val compose = createComposeRule()

    private fun render(spec: FieldSpec): () -> DraftResult {
        var draft by mutableStateOf(FieldDrafts.empty(spec))
        compose.setContent { FieldInput(spec, draft, onDraftChange = { draft = it }) }
        return { FieldDrafts.toValue(spec, draft) }
    }

    private fun options(vararg values: String) = values.map { FieldOption(it, it.replaceFirstChar(Char::uppercase)) }

    private fun typed(type: String, input: String, expected: FieldValue) {
        val result = render(FieldSpec("custom.t.$type", type, "Polje $type", required = false))
        compose.onNodeWithText("Polje $type").performTextInput(input)
        assertEquals(DraftResult.Value(expected), result())
    }

    @Test fun text() = typed("text", "Novi Sad", FieldValue.Text("Novi Sad"))
    @Test fun textarea() = typed("textarea", "Prvi red", FieldValue.Text("Prvi red"))
    @Test fun number() = typed("number", "8,75", FieldValue.Number(8.75))
    @Test fun date() = typed("date", "15.05.2002", FieldValue.Text("2002-05-15"))
    @Test fun email() = typed("email", "mila@example.com", FieldValue.Text("mila@example.com"))
    @Test fun tel() = typed("tel", "+381641234567", FieldValue.Text("+381641234567"))

    @Test fun select() {
        val result = render(FieldSpec("personal.sex", "select", "Pol", required = true, options = options("male", "female")))
        compose.onNodeWithText("Izaberite…").performClick()
        compose.onNodeWithText("Female").performClick()
        assertEquals(DraftResult.Value(FieldValue.Text("female")), result())
    }

    @Test fun radio() {
        val result = render(FieldSpec("custom.t.radio", "radio", "Smer", required = false, options = options("a", "b")))
        compose.onNodeWithText("B").performClick()
        assertEquals(DraftResult.Value(FieldValue.Text("b")), result())
    }

    @Test fun multiselect() {
        val result = render(FieldSpec("custom.t.multi", "multiselect", "Kanali", required = false, options = options("email", "sms", "post")))
        compose.onNodeWithText("Post").performClick()
        compose.onNodeWithText("Email").performClick()
        compose.onNodeWithText("Post").performClick()
        assertEquals(DraftResult.Value(FieldValue.Choices(listOf("email"))), result())
    }

    @Test fun boolean() {
        val result = render(FieldSpec("custom.t.ok", "boolean", "Saglasnost", required = true))
        compose.onNodeWithText("Ne").performClick()
        assertEquals(DraftResult.Value(FieldValue.Flag(false)), result())
    }
}
