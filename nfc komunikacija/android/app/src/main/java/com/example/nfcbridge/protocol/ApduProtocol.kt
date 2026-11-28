package com.example.nfcbridge.protocol

import java.nio.ByteBuffer
import java.security.MessageDigest
import java.nio.charset.CodingErrorAction
import java.util.UUID

object ApduProtocol {
    val AID = byteArrayOf(0xF0.toByte(),0x01,0x02,0x03,0x04,0x05,0x06)
    const val VERSION = 1
    const val MAX_PAYLOAD = 65536
    const val CHUNK_SIZE = 200
    const val CLA = 0x80
    const val SELECT = 0xA4
    const val GET_CAPABILITIES = 0x10
    const val GET_STATUS = 0x11
    const val BEGIN_REQUEST = 0x20
    const val WRITE_CHUNK = 0x21
    const val COMMIT_REQUEST = 0x22
    const val GET_RESPONSE_INFO = 0x30
    const val READ_CHUNK = 0x31
    const val ACK_RESPONSE = 0x32
    const val ABORT_TRANSFER = 0x40
    const val OK = 0x9000
    const val WRONG_LENGTH = 0x6700
    const val NOT_FOUND = 0x6A82
    const val WRONG_PARAMS = 0x6A86
    const val CONDITIONS = 0x6985
    const val UNSUPPORTED_INS = 0x6D00
    const val UNSUPPORTED_CLA = 0x6E00
    const val INTERNAL_ERROR = 0x6F00
    fun uuidBytes(id: UUID): ByteArray = ByteBuffer.allocate(16).putLong(id.mostSignificantBits).putLong(id.leastSignificantBits).array()
    fun uuid(bytes: ByteArray): UUID { require(bytes.size==16); val b=ByteBuffer.wrap(bytes); return UUID(b.long,b.long) }
    fun sha256(bytes: ByteArray): ByteArray = MessageDigest.getInstance("SHA-256").digest(bytes)
    fun decodeUtf8(bytes:ByteArray):String=Charsets.UTF_8.newDecoder().onMalformedInput(CodingErrorAction.REPORT).onUnmappableCharacter(CodingErrorAction.REPORT).decode(ByteBuffer.wrap(bytes)).toString()
}

data class Command(val cla: Int,val ins: Int,val p1: Int,val p2: Int,val data: ByteArray,val le: Int?)
data class ApduResponse(val data: ByteArray,val status: Int)

object ApduCodec {
    fun command(ins:Int,data:ByteArray=byteArrayOf(),cla:Int=ApduProtocol.CLA,p1:Int=0,p2:Int=0,le:Int?=null):ByteArray {
        require(data.size<=255 && (le==null || le in 0..255))
        return byteArrayOf(cla.toByte(),ins.toByte(),p1.toByte(),p2.toByte(),data.size.toByte())+data+(if(le==null) byteArrayOf() else byteArrayOf(le.toByte()))
    }
    fun select():ByteArray=command(ApduProtocol.SELECT,ApduProtocol.AID,cla=0,p1=4,p2=0,le=0)
    fun parseCommand(raw:ByteArray):Command {
        require(raw.size>=5) { "APDU too short" }
        val n=raw[4].toInt() and 255
        require(raw.size==5+n || raw.size==6+n) { "Invalid Lc/Le" }
        return Command(raw[0].toInt() and 255,raw[1].toInt() and 255,raw[2].toInt() and 255,raw[3].toInt() and 255,raw.copyOfRange(5,5+n),if(raw.size==6+n) raw.last().toInt() and 255 else null)
    }
    fun response(data:ByteArray=byteArrayOf(),status:Int=ApduProtocol.OK):ByteArray=data+byteArrayOf((status ushr 8).toByte(),status.toByte())
    fun parseResponse(raw:ByteArray):ApduResponse { require(raw.size>=2);return ApduResponse(raw.copyOfRange(0,raw.size-2),((raw[raw.size-2].toInt() and 255) shl 8) or (raw.last().toInt() and 255)) }
}
