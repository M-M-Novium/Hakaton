package com.example.nfcbridge.nfc

import android.nfc.Tag
import android.nfc.tech.IsoDep
import com.example.nfcbridge.protocol.*
import java.nio.ByteBuffer
import java.util.UUID

class NfcReaderTransport(private val event:(String)->Unit) {
    companion object { const val TRANSCEIVE_TIMEOUT_MS = 30_000 }
    data class Result(val delivered:Boolean,val response:String?)
    fun exchange(tag:Tag,requestId:UUID,requestText:String,allowRequestSend:Boolean=true,onResponseVerified:(String)->Unit):Result {
        val iso=IsoDep.get(tag)?:throw IllegalStateException("ISO_DEP_NOT_SUPPORTED")
        iso.connect()
        try {
            iso.timeout=TRANSCEIVE_TIMEOUT_MS
            event("ISO-DEP APDU timeout: ${iso.timeout} ms")
            val max=iso.maxTransceiveLength
            if(max<226)throw IllegalStateException("ISO_DEP_TRANSCEIVE_LIMIT_TOO_SMALL: $max")
            fun call(ins:Int,data:ByteArray=byteArrayOf()):ByteArray {
                val apdu=ApduCodec.command(ins,data)
                if(apdu.size>max)throw IllegalStateException("APDU exceeds device limit")
                val result=ApduCodec.parseResponse(iso.transceive(apdu))
                if(result.status!=ApduProtocol.OK)throw IllegalStateException("APDU ${ins.toString(16)} returned ${result.status.toString(16)}")
                return result.data
            }
            val selected=ApduCodec.parseResponse(iso.transceive(ApduCodec.select()))
            if(selected.status!=ApduProtocol.OK)throw IllegalStateException("AID selection failed: ${selected.status.toString(16)}")
            event("Application AID selected")
            val caps=call(ApduProtocol.GET_CAPABILITIES)
            if(caps.size!=7||caps[0].toInt()!=ApduProtocol.VERSION)throw IllegalStateException("UNSUPPORTED_PROTOCOL_VERSION")
            val peerChunk=ByteBuffer.wrap(caps,1,2).short.toInt() and 65535
            val peerMax=ByteBuffer.wrap(caps,3,4).int
            if(peerChunk !in 1..200||peerMax<requestText.toByteArray(Charsets.UTF_8).size)throw IllegalStateException("PAYLOAD_TOO_LARGE")
            val status=call(ApduProtocol.GET_STATUS)
            if(status.size!=17)throw IllegalStateException("INVALID_STATUS")
            val state=status[0].toInt() and 255
            if(state !in 0..2)throw IllegalStateException("INVALID_STATUS")
            if(state!=0 && ApduProtocol.uuid(status.copyOfRange(1,17))!=requestId)throw IllegalStateException("REQUEST_ID_MISMATCH: reset Phone B")
            if(state==0){
                if(!allowRequestSend){event("Response already stored; no new request sent");return Result(false,null)}
                val chunkSize=minOf(peerChunk,ApduProtocol.CHUNK_SIZE,max-25)
                val (meta,chunks)=MessageChunker(chunkSize).split(requestId,requestText.toByteArray(Charsets.UTF_8))
                call(ApduProtocol.BEGIN_REQUEST,meta.encode())
                for((i,chunk) in chunks.withIndex()){call(ApduProtocol.WRITE_CHUNK,chunk.encode());event("Sending request fragment ${i+1}/${chunks.size}")}
                call(ApduProtocol.COMMIT_REQUEST,ApduProtocol.uuidBytes(meta.transferId))
                event("Request checksum validated by Phone B")
                return Result(true,null)
            }
            if(state==1){event("Request already delivered; waiting for response");return Result(allowRequestSend,null)}
            val meta=TransferMetadata.decode(call(ApduProtocol.GET_RESPONSE_INFO))
            if(meta.requestId!=requestId)throw IllegalStateException("REQUEST_ID_MISMATCH")
            if(max<meta.chunkSize+2)throw IllegalStateException("ISO_DEP_RESPONSE_LIMIT_TOO_SMALL")
            val reassembler=MessageReassembler(meta)
            for(i in 0 until meta.totalChunks){
                val data=ByteBuffer.allocate(18).put(ApduProtocol.uuidBytes(meta.transferId)).putShort(i.toShort()).array()
                val bytes=call(ApduProtocol.READ_CHUNK,data)
                reassembler.add(Fragment(meta.transferId,i,bytes));event("Receiving response fragment ${i+1}/${meta.totalChunks}")
            }
            val response=ApduProtocol.decodeUtf8(reassembler.finish())
            event("Response SHA-256 validated")
            onResponseVerified(response) // Caller must durably store and validate before HCE ACK.
            call(ApduProtocol.ACK_RESPONSE,ApduProtocol.uuidBytes(requestId)+ApduProtocol.uuidBytes(meta.transferId))
            event("Phone B acknowledged stored response")
            return Result(true,response)
        } finally {try{iso.close()}catch(_:Exception){}}
    }
}
