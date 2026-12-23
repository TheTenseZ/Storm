using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;

sealed record IdentityProof(byte[] PublicKey,byte[] Signature);

// The short numeric ID is for lookup. Authentication always checks the full public key.
sealed class StormIdentity : IDisposable {
    const string StorageKey="storm-identity-v1";
    readonly ECDsa signer;
    readonly byte[] key;
    public string Id=>Number(key);
    public byte[] PublicKey=>key.ToArray();
    public byte[] SignSync(byte[] bytes)=>signer.SignData(bytes,HashAlgorithmName.SHA256);
    public static bool CheckSync(byte[] key,byte[] bytes,byte[] signature){
        if(key is not {Length:64}||signature is not {Length:64})return false;
        using var verifier=ECDsa.Create(new ECParameters{Curve=ECCurve.NamedCurves.nistP256,
            Q=new ECPoint{X=key[..32],Y=key[32..]}});
        return verifier.VerifyData(bytes,signature,HashAlgorithmName.SHA256);
    }
    public static string Handle(string name,string id)=>name.Trim()+"#"+id[^4..];
    public static bool IsHandle(string text)=>text.Length is >=6 and <=21&&text[^5]=='#'
        &&text[^4..].All(char.IsAsciiDigit)&&text[..^5].Trim().Length==text.Length-5&&!text.Any(char.IsControl);
    StormIdentity(ECDsa signer){
        this.signer=signer;
        var point=signer.ExportParameters(false).Q;
        key=[..point.X!,..point.Y!];
        if(key.Length!=64)throw new CryptographicException();
    }
    public static string Number(byte[] publicKey){
        var value=BinaryPrimitives.ReadUInt64BigEndian(SHA256.HashData(publicKey));
        return (value%10000000000000000UL).ToString("D16",System.Globalization.CultureInfo.InvariantCulture);
    }
    public static StormIdentity Load(Store db){
        var signer=ECDsa.Create(ECCurve.NamedCurves.nistP256);
        try{
            var saved=db.Read(StorageKey);
            if(saved==null){
                var raw=signer.ExportPkcs8PrivateKey();
                try{
#if LOCAL_TEST
                    // Disposable test databases only. The Windows application always uses DPAPI.
                    db.Write(StorageKey,Convert.ToBase64String(raw));
#else
                    db.Write(StorageKey,Convert.ToBase64String(ProtectedData.Protect(raw,null,DataProtectionScope.CurrentUser)));
#endif
                }finally{CryptographicOperations.ZeroMemory(raw);}
            }else{
                var raw=Convert.FromBase64String(saved);
#if !LOCAL_TEST
                raw=ProtectedData.Unprotect(raw,null,DataProtectionScope.CurrentUser);
#endif
                try{
                    signer.ImportPkcs8PrivateKey(raw,out int used);
                    if(used!=raw.Length||signer.ExportParameters(false).Curve.Oid.Value!=ECCurve.NamedCurves.nistP256.Oid.Value)
                        throw new CryptographicException();
                }finally{CryptographicOperations.ZeroMemory(raw);}
            }
            return new StormIdentity(signer);
        }catch{signer.Dispose();throw;}
    }
    static byte[] LoginData(string challenge,string fingerprint,SocialCommand login)=>
        JsonSerializer.SerializeToUtf8Bytes(new object[]{"STORM/login/v1",challenge,fingerprint,login.Code,login.Key,login.Value,login.Avatar});
    public IdentityProof Prove(string challenge,string fingerprint,SocialCommand login)=>
        new(key,signer.SignData(LoginData(challenge,fingerprint,login),HashAlgorithmName.SHA256));
    public static bool Verify(string challenge,string fingerprint,SocialCommand login){
        if(login.Proof is not {PublicKey.Length:64,Signature.Length:64} proof)return false;
        try{
            using var verifier=ECDsa.Create(new ECParameters{
                Curve=ECCurve.NamedCurves.nistP256,
                Q=new ECPoint{X=proof.PublicKey[..32],Y=proof.PublicKey[32..]}
            });
            return verifier.VerifyData(LoginData(challenge,fingerprint,login),proof.Signature,HashAlgorithmName.SHA256);
        }catch(Exception e)when(e is CryptographicException or ArgumentException){return false;}
    }
    public void Dispose()=>signer.Dispose();
}
