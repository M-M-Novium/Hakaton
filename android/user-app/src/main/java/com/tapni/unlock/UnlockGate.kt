package com.tapni.unlock

import android.app.KeyguardManager
import android.content.Context
import androidx.biometric.BiometricManager
import androidx.biometric.BiometricManager.Authenticators.BIOMETRIC_WEAK
import androidx.biometric.BiometricManager.Authenticators.DEVICE_CREDENTIAL
import androidx.biometric.BiometricPrompt
import androidx.core.content.ContextCompat
import androidx.fragment.app.FragmentActivity
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow

sealed interface AuthResult {
    data object Success : AuthResult
    data object Cancelled : AuthResult
    data class Failed(val message: String) : AuthResult
}

/** The phone's own lock: fingerprint, face or screen lock. */
interface DeviceLock {
    /** False when the phone has no screen lock at all. */
    fun isAvailable(): Boolean
    fun authenticate(onResult: (AuthResult) -> Unit)
}

sealed interface GateState {
    data object Locked : GateState
    data object Unlocking : GateState
    data object Unlocked : GateState

    /** No screen lock on the phone: the app works, with a warning (mobile-profile spec, "Otključavanje aplikacije"). */
    data object Unprotected : GateState
    data class Refused(val message: String) : GateState
}

/** Guards the profile and prepared responses; locks again whenever the app goes to the background. */
class UnlockGate(private val lock: DeviceLock) {
    private val mutableState = MutableStateFlow<GateState>(GateState.Locked)
    val state: StateFlow<GateState> = mutableState.asStateFlow()

    fun unlock() {
        if (mutableState.value == GateState.Unlocking || mutableState.value == GateState.Unlocked) return
        if (!lock.isAvailable()) {
            mutableState.value = GateState.Unprotected
            return
        }
        mutableState.value = GateState.Unlocking
        lock.authenticate { result ->
            mutableState.value = when (result) {
                AuthResult.Success -> GateState.Unlocked
                AuthResult.Cancelled -> GateState.Refused("Otključavanje je otkazano.")
                is AuthResult.Failed -> GateState.Refused(result.message)
            }
        }
    }

    /** The app left the foreground. The system prompt itself can stop the activity, so it does not count. */
    fun onBackground() {
        if (mutableState.value == GateState.Unlocked) mutableState.value = GateState.Locked
    }
}

class AndroidDeviceLock(private val activity: FragmentActivity) : DeviceLock {
    private val authenticators = BIOMETRIC_WEAK or DEVICE_CREDENTIAL

    override fun isAvailable(): Boolean {
        if (BiometricManager.from(activity).canAuthenticate(authenticators) == BiometricManager.BIOMETRIC_SUCCESS) return true
        // Before Android 11 the credential-only check can report an error although a PIN or pattern is set.
        return activity.getSystemService(Context.KEYGUARD_SERVICE).let { it is KeyguardManager && it.isDeviceSecure }
    }

    override fun authenticate(onResult: (AuthResult) -> Unit) {
        val prompt = BiometricPrompt(
            activity,
            ContextCompat.getMainExecutor(activity),
            object : BiometricPrompt.AuthenticationCallback() {
                override fun onAuthenticationSucceeded(result: BiometricPrompt.AuthenticationResult) = onResult(AuthResult.Success)

                override fun onAuthenticationError(errorCode: Int, errString: CharSequence) = onResult(
                    when (errorCode) {
                        BiometricPrompt.ERROR_USER_CANCELED, BiometricPrompt.ERROR_NEGATIVE_BUTTON, BiometricPrompt.ERROR_CANCELED -> AuthResult.Cancelled
                        else -> AuthResult.Failed(errString.toString())
                    },
                )
                // A single unrecognised finger: the prompt stays open and lets the user try again.
            },
        )
        prompt.authenticate(
            BiometricPrompt.PromptInfo.Builder()
                .setTitle("Otključajte TapNi")
                .setSubtitle("Za prikaz profila i pripremljenih odgovora")
                .setAllowedAuthenticators(authenticators)
                .build(),
        )
    }
}
