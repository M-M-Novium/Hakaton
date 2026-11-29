package com.tapni.profile

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.Checkbox
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp

/**
 * One input for any of the 10 MVP field types (catalog/field-types.json). Stateless: it shows [draft] and reports
 * every change through [onDraftChange]; [FieldDrafts] turns the draft into a value and [error] is shown under it.
 */
@Composable
fun FieldInput(
    spec: FieldSpec,
    draft: FieldDraft,
    onDraftChange: (FieldDraft) -> Unit,
    modifier: Modifier = Modifier,
    error: String? = null,
) {
    val label = if (spec.required) "${spec.label} *" else spec.label
    Column(modifier = modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        when (spec.type) {
            "text", "textarea", "number", "date", "email", "tel" -> TypedInput(spec, label, (draft as? FieldDraft.Typed)?.text.orEmpty(), error) {
                onDraftChange(FieldDraft.Typed(it))
            }
            "select" -> SelectInput(spec, label, picked(draft).firstOrNull()) { onDraftChange(FieldDraft.Picked(setOfNotNull(it))) }
            "radio" -> {
                Text(label, style = MaterialTheme.typography.bodyLarge)
                spec.options.forEach { option ->
                    ChoiceRow(option.label, picked(draft).contains(option.value), Role.RadioButton, isRadio = true) {
                        onDraftChange(FieldDraft.Picked(setOf(option.value)))
                    }
                }
            }
            "multiselect" -> {
                Text(label, style = MaterialTheme.typography.bodyLarge)
                val chosen = picked(draft)
                spec.options.forEach { option ->
                    val isChosen = chosen.contains(option.value)
                    ChoiceRow(option.label, isChosen, Role.Checkbox, isRadio = false) {
                        onDraftChange(FieldDraft.Picked(if (isChosen) chosen - option.value else chosen + option.value))
                    }
                }
            }
            "boolean" -> {
                Text(label, style = MaterialTheme.typography.bodyLarge)
                val answer = (draft as? FieldDraft.Answered)?.answer
                ChoiceRow("Da", answer == true, Role.RadioButton, isRadio = true) { onDraftChange(FieldDraft.Answered(true)) }
                ChoiceRow("Ne", answer == false, Role.RadioButton, isRadio = true) { onDraftChange(FieldDraft.Answered(false)) }
            }
            else -> Text("$label: ovaj tip polja aplikacija još ne podržava.", color = MaterialTheme.colorScheme.error)
        }
        if (error != null && spec.type !in typedTypes) {
            Text(error, color = MaterialTheme.colorScheme.error, style = MaterialTheme.typography.bodySmall)
        }
    }
}

private val typedTypes = setOf("text", "textarea", "number", "date", "email", "tel")

private fun picked(draft: FieldDraft): Set<String> = (draft as? FieldDraft.Picked)?.values.orEmpty()

@Composable
private fun TypedInput(spec: FieldSpec, label: String, text: String, error: String?, onChange: (String) -> Unit) {
    val keyboard = when (spec.type) {
        "number" -> KeyboardType.Decimal
        "date" -> KeyboardType.Number
        "email" -> KeyboardType.Email
        "tel" -> KeyboardType.Phone
        else -> KeyboardType.Text
    }
    OutlinedTextField(
        value = text,
        onValueChange = onChange,
        label = { Text(label) },
        placeholder = if (spec.type == "date") ({ Text("DD.MM.GGGG") }) else null,
        singleLine = spec.type != "textarea",
        minLines = if (spec.type == "textarea") 3 else 1,
        isError = error != null,
        supportingText = error?.let { { Text(it) } },
        keyboardOptions = KeyboardOptions(keyboardType = keyboard),
        modifier = Modifier.fillMaxWidth(),
    )
}

@Composable
private fun SelectInput(spec: FieldSpec, label: String, selected: String?, onSelect: (String?) -> Unit) {
    var expanded by remember { mutableStateOf(false) }
    Text(label, style = MaterialTheme.typography.bodyLarge)
    Box {
        OutlinedButton(onClick = { expanded = true }, modifier = Modifier.fillMaxWidth()) {
            Text(spec.options.firstOrNull { it.value == selected }?.label ?: "Izaberite…")
        }
        DropdownMenu(expanded = expanded, onDismissRequest = { expanded = false }) {
            if (!spec.required) {
                DropdownMenuItem(text = { Text("— bez vrednosti —") }, onClick = { expanded = false; onSelect(null) })
            }
            spec.options.forEach { option ->
                DropdownMenuItem(text = { Text(option.label) }, onClick = { expanded = false; onSelect(option.value) })
            }
        }
    }
}

@Composable
private fun ChoiceRow(text: String, isSelected: Boolean, role: Role, isRadio: Boolean, onClick: () -> Unit) {
    val interaction = if (isRadio) {
        Modifier.selectable(selected = isSelected, role = role, onClick = onClick)
    } else {
        Modifier.toggleable(value = isSelected, role = role, onValueChange = { onClick() })
    }
    Row(
        modifier = Modifier.fillMaxWidth().then(interaction),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        // The row handles the click so the whole line is one touch target.
        if (isRadio) RadioButton(selected = isSelected, onClick = null) else Checkbox(checked = isSelected, onCheckedChange = null)
        Text(text)
    }
}
