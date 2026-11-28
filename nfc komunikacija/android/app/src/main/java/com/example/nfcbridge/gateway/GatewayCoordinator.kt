package com.example.nfcbridge.gateway

import android.content.Context
import android.nfc.Tag
import android.os.SystemClock
import android.provider.Settings
import com.example.nfcbridge.network.GatewayWebSocketClient
import com.example.nfcbridge.nfc.NfcReaderTransport
import com.example.nfcbridge.protocol.ApduProtocol
import com.example.nfcbridge.util.AppEvents
import org.json.JSONObject
import java.util.UUID
import java.util.concurrent.Executors
import java.util.concurrent.RejectedExecutionException
import java.util.concurrent.atomic.AtomicBoolean

/** UI-independent bridge. The NFC callback only queues work; all transceive calls run on one worker. */
class GatewayCoordinator(private val context:Context,private val changed:()->Unit) {
    val repository=GatewayRepository(context)
    private val worker=Executors.newSingleThreadExecutor()
    private val busy=AtomicBoolean(false)
    @Volatile var networkStatus="Disconnected";private set
    @Volatile var transferProgress="—";private set
    private var pendingUrl=""
    private val deviceId=Settings.Secure.getString(context.contentResolver,Settings.Secure.ANDROID_ID) ?: "android-gateway"
    private val socket=GatewayWebSocketClient(deviceId,{onMessage(it)},{ s->networkStatus=s;log(s);changed() })
    private fun log(s:String){AppEvents.log(context,"GATEWAY",s);changed()}
    private fun message(type:String,id:UUID?,extra:(JSONObject)->Unit={}):JSONObject=JSONObject().put("protocolVersion",1).put("type",type).put("requestId",id?.toString()).also(extra)
    fun connect(url:String){pendingUrl=url;socket.connect(url)}
    fun disconnect(){socket.disconnect()}
    fun isConnected()=socket.isConnected()
    fun savedUrl():String=context.getSharedPreferences("gateway",0).getString("serverUrl","") ?: ""
    private fun onMessage(m:JSONObject){
        try {
            if(m.optInt("protocolVersion",1)!=1)throw IllegalArgumentException("UNSUPPORTED_PROTOCOL_VERSION")
            when(m.getString("type")) {
                "HELLO"->{context.getSharedPreferences("gateway",0).edit().putString("serverUrl",pendingUrl).apply();forwardPending()}
                "REQUEST"->{
                    val id=UUID.fromString(m.getString("requestId"))
                    val text=m.getString("payloadText")
                    require(text.toByteArray(Charsets.UTF_8).size<=ApduProtocol.MAX_PAYLOAD){"PAYLOAD_TOO_LARGE"}
                    JSONObject(text)
                    val fresh=repository.accept(id,text)
                    if(fresh)log("Request received $id; waiting for NFC contact") else log("Duplicate request $id ignored")
                    socket.send(message("REQUEST_ACCEPTED",id))
                    changed()
                }
                "RESPONSE_RECEIVED"->{
                    val id=UUID.fromString(m.getString("requestId"));val r=repository.get()
                    if(r?.requestId==id){repository.state(id,"COMPLETED");log("Round-trip completed; laptop acknowledged response")}
                }
                "STATUS"->{if(m.optString("action")=="CANCEL"){val id=UUID.fromString(m.getString("requestId"));if(repository.get()?.requestId==id){repository.state(id,"CANCELLED");log("Request cancelled by laptop")}}}
                "ERROR"->log("Server error: ${m.optString("code")}")
            }
        } catch(e:Exception){log("Rejected WebSocket message: ${e.message}");socket.send(message("ERROR",null){it.put("code",e.message?:"INVALID_MESSAGE")})}
    }
    private fun forwardPending(){val r=repository.get()?:return
        if(r.responseText!=null && r.state=="FORWARDING_RESPONSE"){
            val sent=socket.send(message("RESPONSE",r.requestId){it.put("payloadText",r.responseText)})
            if(sent)log("Verified response forwarded to laptop")
        } else if(r.state=="WAITING_FOR_SECOND_TAP")socket.send(message("REQUEST_DELIVERED",r.requestId))
    }
    fun onTag(tag:Tag){if(!busy.compareAndSet(false,true))return
        try { worker.execute { try {
            val r=repository.get()?:run{log("NFC client detected; no pending request");return@execute}
            if(r.state=="COMPLETED"||r.state=="CANCELLED")return@execute
            val started=SystemClock.elapsedRealtime()
            log("NFC client detected for ${r.requestId}; request ${r.requestText.toByteArray(Charsets.UTF_8).size} bytes")
            val transport=NfcReaderTransport { event->if(event.contains("fragment"))transferProgress=event;log(event);socket.send(message("STATUS",r.requestId){it.put("event",event)}) }
            val result=transport.exchange(tag,r.requestId,r.requestText,allowRequestSend=r.state!="FORWARDING_RESPONSE"){text->
                JSONObject(text) // Reject malformed response before durable storage and HCE ACK.
                require(text.toByteArray(Charsets.UTF_8).size<=ApduProtocol.MAX_PAYLOAD)
                require(repository.get()?.state!="CANCELLED"){"REQUEST_CANCELLED"}
                repository.response(r.requestId,text)
                log("Verified response durably stored: ${text.toByteArray(Charsets.UTF_8).size} bytes")
            }
            if(result.response!=null || r.state=="FORWARDING_RESPONSE")forwardPending()
            else if(result.delivered && repository.get()?.state!="CANCELLED"){repository.state(r.requestId,"WAITING_FOR_SECOND_TAP");socket.send(message("REQUEST_DELIVERED",r.requestId));log("Request delivered; waiting for response")}
            log("NFC contact finished in ${SystemClock.elapsedRealtime()-started} ms")
        } catch(e:Exception){log("TRANSFER_INTERRUPTED: ${e.message}; bring phones together again")}
        finally{busy.set(false);changed()}
        } } catch(_:RejectedExecutionException){busy.set(false)}
    }
    fun cancel(){val r=repository.get()?:return;repository.state(r.requestId,"CANCELLED");socket.send(message("STATUS",r.requestId){it.put("action","CANCEL")});log("Request cancelled locally")}
    fun close(){socket.shutdown();worker.shutdownNow()}
}
