package com.tapni.unlock

import org.junit.Assert.assertEquals
import org.junit.Test

class UnlockGateTest {
    private class FakeLock(private val available: Boolean, private val result: AuthResult) : DeviceLock {
        var prompts = 0
        override fun isAvailable() = available
        override fun authenticate(onResult: (AuthResult) -> Unit) {
            prompts++
            onResult(result)
        }
    }

    @Test fun `successful unlock shows the data until the app goes to the background`() {
        val gate = UnlockGate(FakeLock(available = true, result = AuthResult.Success))

        gate.unlock()
        val unlocked = gate.state.value
        gate.onBackground()

        assertEquals(GateState.Unlocked, unlocked)
        assertEquals(GateState.Locked, gate.state.value)
    }

    @Test fun `cancelled unlock keeps the data hidden and can be retried`() {
        val lock = FakeLock(available = true, result = AuthResult.Cancelled)
        val gate = UnlockGate(lock)

        gate.unlock()
        gate.unlock()

        assertEquals(GateState.Refused("Otključavanje je otkazano."), gate.state.value)
        assertEquals(2, lock.prompts)
    }

    @Test fun `phone without a lock works with a warning and never prompts`() {
        val lock = FakeLock(available = false, result = AuthResult.Success)
        val gate = UnlockGate(lock)

        gate.unlock()

        assertEquals(GateState.Unprotected, gate.state.value)
        assertEquals(0, lock.prompts)
    }
}
