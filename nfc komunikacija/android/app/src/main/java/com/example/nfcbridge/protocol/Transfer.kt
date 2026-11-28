package com.example.nfcbridge.protocol

import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.util.UUID

data class TransferMetadata(val transferId:UUID,val requestId:UUID,val totalBytes:Int,val chunkSize:Int,val totalChunks:Int,val checksum:ByteArray) {
    init { require(checksum.size==32); require(totalBytes in 1..ApduProtocol.MAX_PAYLOAD); require(chunkSize in 1..ApduProtocol.CHUNK_SIZE); require(totalChunks in 1..65535 && totalChunks==(totalBytes+chunkSize-1)/chunkSize) }
    fun encode():ByteArray=ByteBuffer.allocate(73).order(ByteOrder.BIG_ENDIAN).put(ApduProtocol.VERSION.toByte()).put(ApduProtocol.uuidBytes(transferId)).put(ApduProtocol.uuidBytes(requestId)).putInt(totalBytes).putShort(chunkSize.toShort()).putShort(totalChunks.toShort()).put(checksum).array()
    companion object { fun decode(bytes:ByteArray):TransferMetadata { require(bytes.size==73); val b=ByteBuffer.wrap(bytes).order(ByteOrder.BIG_ENDIAN);require((b.get().toInt() and 255)==ApduProtocol.VERSION);val t=ByteArray(16);b.get(t);val r=ByteArray(16);b.get(r);val len=b.int;val size=b.short.toInt() and 65535;val chunks=b.short.toInt() and 65535;val hash=ByteArray(32);b.get(hash);return TransferMetadata(ApduProtocol.uuid(t),ApduProtocol.uuid(r),len,size,chunks,hash) } }
}

data class Fragment(val transferId:UUID,val index:Int,val bytes:ByteArray) {
    fun encode():ByteArray=ByteBuffer.allocate(20+bytes.size).put(ApduProtocol.uuidBytes(transferId)).putShort(index.toShort()).putShort(bytes.size.toShort()).put(bytes).array()
    companion object { fun decode(raw:ByteArray):Fragment { require(raw.size>=20);val b=ByteBuffer.wrap(raw);val id=ByteArray(16);b.get(id);val index=b.short.toInt() and 65535;val size=b.short.toInt() and 65535;require(size==b.remaining());return Fragment(ApduProtocol.uuid(id),index,ByteArray(size).also { b.get(it) }) } }
}

class MessageChunker(private val chunkSize:Int=ApduProtocol.CHUNK_SIZE) {
    init { require(chunkSize in 1..ApduProtocol.CHUNK_SIZE) }
    fun split(requestId:UUID,payload:ByteArray):Pair<TransferMetadata,List<Fragment>> {
        require(payload.size in 1..ApduProtocol.MAX_PAYLOAD) { "PAYLOAD_TOO_LARGE" }
        val id=UUID.randomUUID();val count=(payload.size+chunkSize-1)/chunkSize
        val meta=TransferMetadata(id,requestId,payload.size,chunkSize,count,ApduProtocol.sha256(payload))
        return meta to (0 until count).map { i->Fragment(id,i,payload.copyOfRange(i*chunkSize,minOf(payload.size,(i+1)*chunkSize))) }
    }
}

class MessageReassembler(private val meta:TransferMetadata) {
    private val chunks=HashMap<Int,ByteArray>()
    val received get()=chunks.size
    fun add(fragment:Fragment) {
        require(fragment.transferId==meta.transferId) { "INVALID_TRANSFER_ID" }
        require(fragment.index in 0 until meta.totalChunks) { "INVALID_CHUNK_INDEX" }
        require(!chunks.containsKey(fragment.index)) { "DUPLICATE_CHUNK" }
        require(fragment.index==chunks.size) { "CHUNK_OUT_OF_ORDER" }
        val expected=if(fragment.index==meta.totalChunks-1) meta.totalBytes-fragment.index*meta.chunkSize else meta.chunkSize
        require(fragment.bytes.size==expected) { "INVALID_CHUNK_LENGTH" }
        chunks[fragment.index]=fragment.bytes.copyOf()
    }
    fun finish():ByteArray {
        require(chunks.size==meta.totalChunks) { "CHUNK_MISSING" }
        val bytes=ByteArray(meta.totalBytes);var at=0
        for(i in 0 until meta.totalChunks){val chunk=chunks[i]?:throw IllegalArgumentException("CHUNK_MISSING");chunk.copyInto(bytes,at);at+=chunk.size}
        require(at==meta.totalBytes && ApduProtocol.sha256(bytes).contentEquals(meta.checksum)) { "INVALID_CHECKSUM" }
        return bytes
    }
}
