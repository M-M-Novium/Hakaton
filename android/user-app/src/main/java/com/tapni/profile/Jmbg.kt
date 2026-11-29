package com.tapni.profile

/**
 * What a JMBG says for certain about its holder.
 *
 * Layout `DDMMGGGRRBBBK`: day, month, last three digits of the year of birth, registry region, a serial number and a
 * control digit. Only two facts are certain and only when the control digit and the date check out:
 * - date of birth: `GGG` 9xx is 19xx, 0xx is 20xx (8xx would be 18xx);
 * - sex: serial `BBB` 000–499 is male, 500–999 female.
 *
 * The region `RR` is where the number was issued, not necessarily the place of birth, so the app does not fill
 * the place of birth from it. Citizenship and anything else are not encoded at all.
 */
object Jmbg {
    const val KEY = "personal.jmbg"
    const val DATE_OF_BIRTH = "personal.date_of_birth"
    const val SEX = "personal.sex"

    data class Info(val dateOfBirth: String, val sex: String)

    private val weights = intArrayOf(7, 6, 5, 4, 3, 2, 7, 6, 5, 4, 3, 2)

    /**
     * Null unless [text] is 13 digits with a matching control digit and a real date no later than [today]
     * (ISO `YYYY-MM-DD`; null skips that check).
     */
    fun parse(text: String, today: String? = null): Info? {
        val jmbg = text.trim()
        if (jmbg.length != 13 || !jmbg.all { it in '0'..'9' }) return null
        val digits = jmbg.map { it - '0' }
        if (controlDigit(digits) != digits[12]) return null

        val day = digits[0] * 10 + digits[1]
        val month = digits[2] * 10 + digits[3]
        val yyy = digits[4] * 100 + digits[5] * 10 + digits[6]
        val year = if (yyy >= 800) 1000 + yyy else 2000 + yyy
        if (month !in 1..12 || day !in 1..daysIn(year, month)) return null
        val date = "%04d-%02d-%02d".format(year, month, day)
        if (today != null && date > today) return null

        val serial = digits[9] * 100 + digits[10] * 10 + digits[11]
        return Info(date, if (serial < 500) "male" else "female")
    }

    /** Profile values that follow from [jmbg]: date of birth and sex, or nothing when the number is not valid. */
    fun derivedValues(jmbg: String, today: String? = null): Map<String, FieldValue> {
        val info = parse(jmbg, today) ?: return emptyMap()
        return mapOf(DATE_OF_BIRTH to FieldValue.Text(info.dateOfBirth), SEX to FieldValue.Text(info.sex))
    }

    /** `11 - (weighted sum mod 11)`; 10 and 11 give 0. */
    private fun controlDigit(digits: List<Int>): Int {
        val sum = (0 until 12).sumOf { weights[it] * digits[it] }
        val m = 11 - sum % 11
        return if (m > 9) 0 else m
    }

    // java.time needs API 26; minSdk is 24.
    private fun daysIn(year: Int, month: Int): Int = when (month) {
        2 -> if ((year % 4 == 0 && year % 100 != 0) || year % 400 == 0) 29 else 28
        4, 6, 9, 11 -> 30
        else -> 31
    }
}
