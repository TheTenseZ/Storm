using System.Buffers.Binary;

// Reuse the group's signed session and authenticated record codec for direct game traffic.
sealed class SecureGameStream(Stream wire,byte[] session,bool client):Stream {
    ulong sent,received;
    ReadOnlyMemory<byte> pending;
    static byte[] Context(bool fromClient,ulong index){
        var data=new byte[9];data[0]=fromClient?(byte)1:(byte)0;
        BinaryPrimitives.WriteUInt64BigEndian(data.AsSpan(1),index);
        return data;
    }
    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> data,CancellationToken token=default){
        while(data.Length!=0){
            int n=Math.Min(data.Length,16384);
            byte[] packet=SealedData.Encrypt(session,data[..n].ToArray(),Context(client,sent++));
            var header=new byte[2];BinaryPrimitives.WriteUInt16BigEndian(header,(ushort)packet.Length);
            await wire.WriteAsync(header,token);await wire.WriteAsync(packet,token);
            data=data[n..];
        }
    }
    public override async ValueTask<int> ReadAsync(Memory<byte> data,CancellationToken token=default){
        if(data.IsEmpty)return 0;
        if(pending.IsEmpty){
            var header=new byte[2];
            if(await wire.ReadAtLeastAsync(header,2,false,token)!=2)return 0;
            int size=BinaryPrimitives.ReadUInt16BigEndian(header);
            if(size is <=28 or >16412)throw new InvalidDataException();
            var payload=new byte[size];await wire.ReadExactlyAsync(payload,token);
            pending=SealedData.Decrypt(session,payload,Context(!client,received++));
        }
        int n=Math.Min(data.Length,pending.Length);
        pending[..n].CopyTo(data);pending=pending[n..];return n;
    }
    public override bool CanRead=>true;
    public override bool CanWrite=>true;
    public override bool CanSeek=>false;
    public override long Length=>throw new NotSupportedException();
    public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
    public override void Flush(){}
    public override int Read(byte[] b,int o,int n)=>throw new NotSupportedException();
    public override void Write(byte[] b,int o,int n)=>throw new NotSupportedException();
    public override long Seek(long n,SeekOrigin o)=>throw new NotSupportedException();
    public override void SetLength(long n)=>throw new NotSupportedException();
}
