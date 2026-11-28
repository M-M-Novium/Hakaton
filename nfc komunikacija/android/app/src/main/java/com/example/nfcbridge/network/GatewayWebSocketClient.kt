package com.example.nfcbridge.network

import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener
import org.json.JSONObject
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit

class GatewayWebSocketClient(private val deviceId:String,private val onMessage:(JSONObject)->Unit,private val onStatus:(String)->Unit) {
    private val client=OkHttpClient.Builder().connectTimeout(30,TimeUnit.SECONDS).pingInterval(15,TimeUnit.SECONDS).build()
    private val scheduler=Executors.newSingleThreadScheduledExecutor()
    @Volatile private var socket:WebSocket?=null
    @Volatile private var connected=false
    @Volatile private var stopped=true
    @Volatile private var generation=0
    private var url=""
    private var attempts=0
    fun connect(address:String){require(address.startsWith("ws://")||address.startsWith("wss://")){"INVALID_SERVER_URL"};disconnect();url=address;stopped=false;attempts=0;val token=++generation;open(token)}
    private fun open(token:Int){if(stopped||token!=generation)return;onStatus("Connecting to $url");socket=client.newWebSocket(Request.Builder().url(url).build(),object:WebSocketListener(){
        override fun onOpen(webSocket:WebSocket,response:Response){if(token!=generation){webSocket.close(1000,"stale");return};connected=true;attempts=0;webSocket.send(JSONObject().put("protocolVersion",1).put("type","HELLO").put("role","GATEWAY").put("deviceId",deviceId).toString());onStatus("Connected")}
        override fun onMessage(webSocket:WebSocket,text:String){if(token!=generation)return;try{onMessage(JSONObject(text))}catch(e:Exception){onStatus("Invalid server message: ${e.message}")}}
        override fun onClosed(webSocket:WebSocket,code:Int,reason:String){disconnected(token,"Closed: $reason")}
        override fun onFailure(webSocket:WebSocket,t:Throwable,response:Response?){disconnected(token,"Connection failed: ${t.message}")}
    })}
    private fun disconnected(token:Int,reason:String){if(token!=generation)return;connected=false;socket=null;if(stopped)return;onStatus(reason);if(attempts>=10){onStatus("Reconnect limit reached. Press Connect to retry.");return};attempts++;val delay=minOf(30000L,1000L shl minOf(attempts-1,5));onStatus("Retry $attempts in ${delay/1000}s");scheduler.schedule({open(token)},delay,TimeUnit.MILLISECONDS)}
    fun send(message:JSONObject):Boolean=socket?.send(message.toString())?:false
    fun isConnected():Boolean=connected && !stopped
    fun disconnect(){generation++;stopped=true;connected=false;socket?.close(1000,"user disconnect");socket=null;onStatus("Disconnected")}
    fun shutdown(){disconnect();scheduler.shutdownNow();client.dispatcher.executorService.shutdown()}
}
