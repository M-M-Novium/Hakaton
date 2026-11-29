package com.tapni.terminal

import com.tapni.protocol.ApduChannel
import com.tapni.protocol.ReadFailure
import com.tapni.protocol.ReadOutcome
import com.tapni.protocol.SubmissionReader
import org.json.JSONException
import org.json.JSONObject

/** What the terminal screen shows; never the content of a response (contracts/terminal-api.md). */
sealed interface TerminalScreen {
    data object Waiting : TerminalScreen
    data object Reading : TerminalScreen
    data object Sending : TerminalScreen
    data class Submitted(val duplicate: Boolean) : TerminalScreen

    /** `422 invalid_submission`: the clerk tells the client what to fix. */
    data object Rejected : TerminalScreen

    /** `404 process_not_found` */
    data object NotHandledHere : TerminalScreen

    /** `409 submission_closed` */
    data object AlreadyProcessed : TerminalScreen

    data object NothingReady : TerminalScreen
    data class Error(val problem: TerminalProblem) : TerminalScreen
}

enum class TerminalProblem {
    ContactLost,
    NotTapni,
    Incompatible,

    /** Unreadable transfer, not a JSON object, or `400 invalid_request`. */
    Unreadable,

    ServerUnavailable,

    /** No settings or `401`. */
    NotConfigured,
}

/**
 * One tap: read the phone's ready response, send it to the server once while the phone is still in contact, and
 * acknowledge the phone only on a server verdict. Nothing is stored or retried; without a verdict the response
 * stays ready on the phone for the next tap.
 */
class TerminalTap(
    private val client: SubmissionClient,
    private val reader: SubmissionReader = SubmissionReader(),
    private val settings: () -> TerminalSettings?,
) {
    fun handle(channel: ApduChannel, onProgress: (TerminalScreen) -> Unit): TerminalScreen {
        val current = settings() ?: return TerminalScreen.Error(TerminalProblem.NotConfigured)
        onProgress(TerminalScreen.Reading)
        var sent: SendResult? = null
        val outcome = reader.read(channel) { _, json ->
            if (!isJsonObject(json)) return@read false
            onProgress(TerminalScreen.Sending)
            val result = client.send(current, json)
            sent = result
            result is SendResult.Accepted || result is SendResult.Rejected
        }
        return screenFor(outcome, sent)
    }

    companion object {
        /** [sent] is the server's answer when the response got that far. */
        fun screenFor(outcome: ReadOutcome, sent: SendResult?): TerminalScreen = when (outcome) {
            ReadOutcome.NothingReady -> TerminalScreen.NothingReady
            is ReadOutcome.Received -> verdictScreen(sent)
            is ReadOutcome.Failed -> when (outcome.reason) {
                ReadFailure.Refused -> when (sent) {
                    SendResult.Unavailable -> TerminalScreen.Error(TerminalProblem.ServerUnavailable)
                    SendResult.NotConfigured -> TerminalScreen.Error(TerminalProblem.NotConfigured)
                    else -> TerminalScreen.Error(TerminalProblem.Unreadable)
                }
                ReadFailure.ContactLost, ReadFailure.Withdrawn -> TerminalScreen.Error(TerminalProblem.ContactLost)
                ReadFailure.NotTapni -> TerminalScreen.Error(TerminalProblem.NotTapni)
                ReadFailure.Incompatible -> TerminalScreen.Error(TerminalProblem.Incompatible)
                ReadFailure.Corrupted, ReadFailure.ProtocolError -> TerminalScreen.Error(TerminalProblem.Unreadable)
            }
        }

        private fun verdictScreen(sent: SendResult?): TerminalScreen = when (sent) {
            is SendResult.Accepted -> TerminalScreen.Submitted(sent.duplicate)
            is SendResult.Rejected -> when (sent.reason) {
                Rejection.InvalidSubmission -> TerminalScreen.Rejected
                Rejection.ProcessNotHere -> TerminalScreen.NotHandledHere
                Rejection.AlreadyProcessed -> TerminalScreen.AlreadyProcessed
                Rejection.Unreadable -> TerminalScreen.Error(TerminalProblem.Unreadable)
            }
            // The reader acknowledges only on a verdict, so these cannot reach a Received outcome.
            SendResult.Unavailable, SendResult.NotConfigured, null -> TerminalScreen.Error(TerminalProblem.Unreadable)
        }

        private fun isJsonObject(text: String): Boolean = try {
            JSONObject(text)
            true
        } catch (_: JSONException) {
            false
        }
    }
}

enum class Tone { Neutral, Progress, Success, Warning, Error }

data class ScreenText(val title: String, val hint: String, val tone: Tone)

/** Serbian texts from contracts/terminal-api.md ("Šta prikazuje terminal"). */
object TerminalTexts {
    fun of(screen: TerminalScreen): ScreenText = when (screen) {
        TerminalScreen.Waiting -> ScreenText("Prislonite telefon", "Otvorite odgovor u TapNi aplikaciji i prislonite otključan telefon.", Tone.Neutral)
        TerminalScreen.Reading -> ScreenText("Čitam…", "Ne pomerajte telefon.", Tone.Progress)
        TerminalScreen.Sending -> ScreenText("Šaljem šalteru…", "Ne pomerajte telefon.", Tone.Progress)
        is TerminalScreen.Submitted -> ScreenText(
            "Predato",
            if (screen.duplicate) "Ovaj odgovor je već bio predat. Radnik ga ima." else "Radnik priprema dokument.",
            Tone.Success,
        )
        TerminalScreen.Rejected -> ScreenText("Odgovor nije prihvaćen", "Radnik će reći šta treba ispraviti.", Tone.Warning)
        TerminalScreen.NotHandledHere -> ScreenText("Pogrešan šalter", "Ovaj proces se ne obrađuje na ovom šalteru.", Tone.Warning)
        TerminalScreen.AlreadyProcessed -> ScreenText("Već obrađeno", "Ovaj odgovor je već odštampan ili odbačen.", Tone.Warning)
        TerminalScreen.NothingReady -> ScreenText("Nema pripremljenog odgovora", "Na telefonu otvorite ekran „Prisloni telefon“.", Tone.Warning)
        is TerminalScreen.Error -> when (screen.problem) {
            TerminalProblem.ContactLost -> ScreenText("Prenos je prekinut", "Prislonite telefon ponovo i držite ga mirno.", Tone.Error)
            TerminalProblem.NotTapni -> ScreenText("Telefon nije prepoznat", "Otvorite TapNi aplikaciju na telefonu.", Tone.Error)
            TerminalProblem.Incompatible -> ScreenText("Telefon i terminal nisu usklađeni", "Ažurirajte TapNi aplikaciju.", Tone.Error)
            TerminalProblem.Unreadable -> ScreenText("Podaci nisu čitljivi", "Pokušajte ponovo.", Tone.Error)
            TerminalProblem.ServerUnavailable -> ScreenText("Server nije dostupan", "Odgovor je i dalje na telefonu. Pokušajte ponovo kasnije.", Tone.Error)
            TerminalProblem.NotConfigured -> ScreenText("Terminal nije podešen", "Odgovor je i dalje na telefonu. Pozovite radnika.", Tone.Error)
        }
    }
}
