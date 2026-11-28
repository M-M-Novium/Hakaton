package com.example.nfcbridge.nfc

import android.nfc.cardemulation.HostApduService
import android.os.Bundle
import com.example.nfcbridge.client.ClientRepository
import com.example.nfcbridge.util.AppEvents
import com.example.nfcbridge.util.ModeStore
import org.json.JSONObject

class NfcHceService:HostApduService() {
    private val handler by lazy { HceProtocolHandler(ClientRepository(this), { text->try{JSONObject(text);true}catch(_:Exception){false} }) { AppEvents.log(this,"CLIENT",it) } }
    override fun processCommandApdu(commandApdu:ByteArray?,extras:Bundle?):ByteArray {
        if(ModeStore.current(this)!="CLIENT")return byteArrayOf(0x69,0x85.toByte())
        if(commandApdu==null)return byteArrayOf(0x67,0x00)
        return handler.process(commandApdu)
    }
    override fun onDeactivated(reason:Int){handler.deactivate();AppEvents.log(this,"CLIENT","NFC contact ended")}
}
