package com.tapni.profile

import org.json.JSONArray
import org.json.JSONTokener

data class FieldOption(val value: String, val label: String)

/** The `validation` object from catalog/profile-keys.json or a field descriptor. */
data class ValidationRules(
    val pattern: String? = null,
    val minLength: Int? = null,
    val maxLength: Int? = null,
    val min: Double? = null,
    val max: Double? = null,
    val message: String? = null,
)

/** One field as the app asks for it: a catalog key, or a process field (contracts/schemas/field-descriptor.schema.json). */
data class FieldSpec(
    val key: String,
    val type: String,
    val label: String,
    val required: Boolean,
    val options: List<FieldOption> = emptyList(),
    val validation: ValidationRules? = null,
)

/** A value in the shape it travels in a submission (contracts/phone-api.md, "Odgovor korisnika"). */
sealed interface FieldValue {
    data class Text(val text: String) : FieldValue
    data class Number(val number: Double) : FieldValue
    data class Flag(val flag: Boolean) : FieldValue
    data class Choices(val values: List<String>) : FieldValue

    /** The value for `org.json`, e.g. when building the `values` object of a submission. */
    fun toJsonValue(): Any = when (this) {
        is Text -> text
        is Number -> if (isWhole(number)) number.toLong() else number
        is Flag -> flag
        is Choices -> JSONArray(values)
    }

    fun toJson(): String = when (this) {
        is Text -> JSONArray(listOf(text)).toString().removePrefix("[").removeSuffix("]")
        is Number -> toJsonValue().toString()
        is Flag -> flag.toString()
        is Choices -> JSONArray(values).toString()
    }

    companion object {
        fun fromJson(json: String): FieldValue = fromJsonValue(JSONTokener(json).nextValue())

        fun fromJsonValue(value: Any?): FieldValue = when (value) {
            is String -> Text(value)
            is Boolean -> Flag(value)
            is kotlin.Number -> Number(value.toDouble())
            is JSONArray -> Choices((0 until value.length()).map { value.getString(it) })
            else -> throw IllegalArgumentException("Unsupported value")
        }

        internal fun isWhole(number: Double) = number % 1.0 == 0.0 && kotlin.math.abs(number) < 1e15
    }
}

/** Why a value is not accepted; the first four are the server's `reason` codes. */
enum class Reason { Required, Type, Format, Option, NotInCatalog }

/**
 * The server's verification rules (backend SubmissionValidator, contracts/phone-api.md "Pravila verifikacije"),
 * applied in the app before a value is saved or a response is confirmed.
 */
object FieldRules {
    private val email = Regex("^[^@\\s]+@[^@\\s.]+(\\.[^@\\s.]+)+$")
    private val isoDate = Regex("^[0-9]{4}-[0-9]{2}-[0-9]{2}$")
    private val stringTypes = setOf("text", "textarea", "email", "tel", "select", "radio")

    /** The 10 MVP types of catalog/field-types.json. */
    val supportedTypes = stringTypes + setOf("date", "number", "boolean", "multiselect")

    fun check(spec: FieldSpec, value: FieldValue?): Reason? {
        if (value == null) return if (spec.required) Reason.Required else null
        if (value is FieldValue.Text && value.text.isEmpty()) return if (spec.required) Reason.Required else Reason.Type
        return when (spec.type) {
            in stringTypes -> if (value is FieldValue.Text) checkOptions(spec, listOf(value.text)) ?: checkText(spec, value.text) else Reason.Type
            "date" -> if (value is FieldValue.Text) checkDate(value.text) else Reason.Type
            "number" -> if (value is FieldValue.Number) checkNumber(spec, value.number) else Reason.Type
            "boolean" -> if (value is FieldValue.Flag) null else Reason.Type
            "multiselect" -> when {
                value !is FieldValue.Choices || value.values.any { it.isEmpty() } -> Reason.Type
                else -> checkOptions(spec, value.values)
            }
            else -> Reason.Type
        }
    }

    fun message(spec: FieldSpec, reason: Reason): String = when (reason) {
        Reason.Required -> "Obavezno polje."
        Reason.Type -> when (spec.type) {
            "date" -> "Unesite datum kao DD.MM.GGGG."
            "number" -> "Unesite broj."
            else -> "Vrednost nije u odgovarajućem obliku."
        }
        Reason.Format -> spec.validation?.message ?: when (spec.type) {
            "email" -> "Unesite ispravnu adresu e-pošte."
            "date" -> "Taj datum ne postoji."
            else -> formatHint(spec.validation)
        }
        Reason.Option -> "Izaberite jednu od ponuđenih opcija."
        Reason.NotInCatalog -> "Ovo polje nije u katalogu profila."
    }

    private fun formatHint(rules: ValidationRules?): String = when {
        rules?.maxLength != null && rules.minLength != null -> "Unesite od ${rules.minLength} do ${rules.maxLength} znakova."
        rules?.maxLength != null -> "Najviše ${rules.maxLength} znakova."
        rules?.minLength != null -> "Najmanje ${rules.minLength} znakova."
        rules?.min != null || rules?.max != null -> "Vrednost je van dozvoljenog opsega."
        else -> "Neispravan oblik."
    }

    private fun checkOptions(spec: FieldSpec, chosen: List<String>): Reason? {
        if (spec.options.isEmpty()) return null
        return if (chosen.all { item -> spec.options.any { it.value == item } }) null else Reason.Option
    }

    private fun checkText(spec: FieldSpec, text: String): Reason? {
        if (spec.type == "email" && !email.matches(text)) return Reason.Format
        val rules = spec.validation ?: return null
        if (rules.minLength != null && text.length < rules.minLength) return Reason.Format
        if (rules.maxLength != null && text.length > rules.maxLength) return Reason.Format
        val pattern = rules.pattern?.takeIf { it.isNotEmpty() } ?: return null
        // Like .NET Regex.IsMatch on the server: a match anywhere, anchors come from the pattern itself.
        val regex = try {
            Regex(pattern)
        } catch (_: IllegalArgumentException) {
            return Reason.Format
        }
        return if (regex.containsMatchIn(text)) null else Reason.Format
    }

    private fun checkDate(text: String): Reason? {
        if (!isoDate.matches(text)) return Reason.Type
        val (year, month, day) = text.split('-').map(String::toInt)
        return if (month in 1..12 && day in 1..daysIn(year, month)) null else Reason.Format
    }

    private fun checkNumber(spec: FieldSpec, number: Double): Reason? {
        if (number.isNaN() || number.isInfinite()) return Reason.Type
        val rules = spec.validation ?: return null
        if (rules.min != null && number < rules.min) return Reason.Format
        if (rules.max != null && number > rules.max) return Reason.Format
        return null
    }

    // java.time needs API 26; minSdk is 24.
    private fun daysIn(year: Int, month: Int): Int = when (month) {
        2 -> if ((year % 4 == 0 && year % 100 != 0) || year % 400 == 0) 29 else 28
        4, 6, 9, 11 -> 30
        else -> 31
    }
}

/** What the input widget holds while the user edits, before it becomes a [FieldValue]. */
sealed interface FieldDraft {
    data class Typed(val text: String) : FieldDraft
    data class Picked(val values: Set<String>) : FieldDraft
    data class Answered(val answer: Boolean?) : FieldDraft
}

sealed interface DraftResult {
    data object Empty : DraftResult
    data class Value(val value: FieldValue) : DraftResult
    data class Invalid(val reason: Reason) : DraftResult
}

/** Converts between what the user types or picks and the stored value, for each of the 10 MVP types. */
object FieldDrafts {
    private val typedDate = Regex("^([0-9]{1,2})\\.([0-9]{1,2})\\.([0-9]{4})\\.?$")

    fun empty(spec: FieldSpec): FieldDraft = when (spec.type) {
        "select", "radio", "multiselect" -> FieldDraft.Picked(emptySet())
        "boolean" -> FieldDraft.Answered(null)
        else -> FieldDraft.Typed("")
    }

    fun fromValue(spec: FieldSpec, value: FieldValue?): FieldDraft = when {
        value == null -> empty(spec)
        value is FieldValue.Text && spec.type == "date" -> FieldDraft.Typed(displayDate(value.text))
        value is FieldValue.Text && spec.type in setOf("select", "radio") -> FieldDraft.Picked(setOf(value.text))
        value is FieldValue.Text -> FieldDraft.Typed(value.text)
        value is FieldValue.Number -> FieldDraft.Typed(displayNumber(value.number))
        value is FieldValue.Flag -> FieldDraft.Answered(value.flag)
        value is FieldValue.Choices -> FieldDraft.Picked(value.values.toSet())
        else -> empty(spec)
    }

    fun toValue(spec: FieldSpec, draft: FieldDraft): DraftResult {
        val value = when (draft) {
            is FieldDraft.Typed -> typedValue(spec, draft.text.trim()) ?: return DraftResult.Empty
            is FieldDraft.Picked -> pickedValue(spec, draft.values) ?: return DraftResult.Empty
            is FieldDraft.Answered -> FieldValue.Flag(draft.answer ?: return DraftResult.Empty)
        }
        if (value is Unparsable) return DraftResult.Invalid(Reason.Type)
        value as FieldValue
        return FieldRules.check(spec.copy(required = false), value)?.let(DraftResult::Invalid) ?: DraftResult.Value(value)
    }

    private object Unparsable

    private fun typedValue(spec: FieldSpec, text: String): Any? {
        if (text.isEmpty()) return null
        return when (spec.type) {
            "number" -> text.replace(',', '.').toDoubleOrNull()?.takeIf { it.isFinite() }?.let(FieldValue::Number) ?: Unparsable
            "date" -> typedDate.matchEntire(text)?.destructured?.let { (day, month, year) ->
                FieldValue.Text("%s-%02d-%02d".format(year, month.toInt(), day.toInt()))
            } ?: Unparsable
            else -> FieldValue.Text(text)
        }
    }

    private fun pickedValue(spec: FieldSpec, picked: Set<String>): FieldValue? {
        if (picked.isEmpty()) return null
        if (spec.type == "multiselect") {
            val offered = spec.options.map { it.value }
            return FieldValue.Choices(offered.filter { it in picked } + picked.filter { it !in offered })
        }
        return FieldValue.Text(picked.first())
    }

    private fun displayDate(iso: String): String {
        val parts = iso.split('-')
        return if (parts.size == 3) "${parts[2]}.${parts[1]}.${parts[0]}" else iso
    }

    private fun displayNumber(number: Double): String =
        if (FieldValue.isWhole(number)) number.toLong().toString() else number.toString().replace('.', ',')
}
