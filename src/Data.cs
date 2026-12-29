using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Zachet
{
    public class Work
    {
        public string Name { get; set; }
        public string Due { get; set; }
        public bool Done { get; set; }
        public bool Submitted { get; set; }
        [JsonIgnore]
        public bool Complete => Done && Submitted;
    }

    public class Subject
    {
        public string Name { get; set; }
        public int Color { get; set; }
        public bool Finished { get; set; }
        public string Grade { get; set; }
        public List<Work> Works { get; set; } = new List<Work>();
        [JsonIgnore]
        public int Count => Works.Count(w => w.Complete);
        [JsonIgnore]
        public bool CanFinish => Works.Count > 0 && Works.All(w => w.Complete);
        public static decimal Percent(int done, int total)
        {
            if (total == 0) return 0;
            if (done == total) return 100;
            return Math.Min(99.9m, Math.Round(100m * done / total, 1, MidpointRounding.AwayFromZero));
        }
        [JsonIgnore]
        public string Progress => $"{Count} из {Works.Count} ({Percent(Count, Works.Count):0.#}%)";

        public void ValidateCompletion()
        {
            if (!CanFinish) Finished = false;
        }
    }

    public sealed class Store : IDisposable
    {
        sealed record Header(string Name, bool Dark, byte[] Salt);
        sealed record Vault(Header Info, byte[] Nonce, byte[] Tag, byte[] Cipher);
        readonly string file;
        readonly FileStream session;
        Header info;
        byte[] key;
        byte[] revision;
        public string Name => info?.Name;
        public bool Exists => info!=null;
        public bool DarkTheme => info?.Dark ?? false;
        public bool UsingBackup { get; private set; }

        public Store(string folder)
        {
            Directory.CreateDirectory(folder);
            file=Path.Combine(folder,"planner.dat");
            session=new FileStream(file+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);
            try
            {
                if(File.Exists(file) || File.Exists(file+".bak"))
                {
                    try { ReadHeader(file); }
                    catch { ReadHeader(file+".bak"); UsingBackup=true; }
                }
            }
            catch { session.Dispose(); throw; }
        }
        void ReadHeader(string path)
        {
            var bytes=File.ReadAllBytes(path);
            var v=JsonSerializer.Deserialize<Vault>(bytes);
            if(v?.Info?.Salt?.Length!=16 || string.IsNullOrWhiteSpace(v.Info.Name) ||
                v.Nonce?.Length!=12 || v.Tag?.Length!=16 || v.Cipher==null)
                throw new InvalidDataException("Повреждён файл профиля.");
            revision=SHA256.HashData(bytes);
            info=v.Info;
        }
        static byte[] Derive(string password,byte[] salt) =>
            Rfc2898DeriveBytes.Pbkdf2(password,salt,600000,HashAlgorithmName.SHA256,32);

        public static List<Subject> Import(string path) => Decode(File.ReadAllBytes(path));
        static List<Subject> Decode(byte[] plain)
        {
            var data=JsonSerializer.Deserialize<List<Subject>>(plain);
            if(data==null || data.Any(s=>s==null || string.IsNullOrWhiteSpace(s.Name) ||
                s.Works==null || s.Works.Any(w=>w==null || string.IsNullOrWhiteSpace(w.Name))))
                throw new InvalidDataException("Повреждены данные предметов.");
            foreach(var s in data) s.ValidateCompletion();
            return data;
        }
        byte[] Current()
        {
            var bytes=File.ReadAllBytes(UsingBackup?file+".bak":file);
            if(!SHA256.HashData(bytes).SequenceEqual(revision))
                throw new IOException("Файл изменился. Открой программу заново.");
            return bytes;
        }
        public List<Subject> Unlock(string password)
        {
            var candidate=Derive(password,info.Salt);
            try
            {
                var data=Decrypt(candidate);
                Lock();
                key=candidate;
                return data;
            }
            catch { CryptographicOperations.ZeroMemory(candidate); throw; }
        }
        List<Subject> Decrypt(byte[] secret)
        {
            var v=JsonSerializer.Deserialize<Vault>(Current());
            var plain=new byte[v.Cipher.Length];
            using var aes=new AesGcm(secret,16);
            try
            {
                aes.Decrypt(v.Nonce,v.Cipher,v.Tag,plain,JsonSerializer.SerializeToUtf8Bytes(v.Info));
                return Decode(plain);
            }
            finally { CryptographicOperations.ZeroMemory(plain); }
        }
        public List<Subject> Load() => Decrypt(key ?? throw new InvalidOperationException());
        public void SetProfile(string name,string current,string password,List<Subject> data,bool dark)
        {
            name=name.Trim();
            if(name.Length<1 || name.Length>40) throw new ArgumentException("Укажи имя от 1 до 40 символов.");
            if(Exists)
            {
                var check=Derive(current,info.Salt);
                try
                {
                    if(key==null || !CryptographicOperations.FixedTimeEquals(check,key))
                        throw new ArgumentException("Неверный текущий пароль.");
                }
                finally { CryptographicOperations.ZeroMemory(check); }
            }
            if(Exists && password.Length==0)
            {
                Write(info with {Name=name},key,data,true);
                return;
            }
            if(password.Length<8 || string.IsNullOrWhiteSpace(password))
                throw new ArgumentException("Придумай пароль длиной от 8 символов.");
            var header=new Header(name,dark,RandomNumberGenerator.GetBytes(16));
            var candidate=Derive(password,header.Salt);
            try { Write(header,candidate,data,true); }
            catch { CryptographicOperations.ZeroMemory(candidate); throw; }
            Lock();
            key=candidate;
        }
        public void Save(List<Subject> data,bool? theme=null)
        {
            if(key==null) throw new InvalidOperationException();
            Write(info with { Dark=theme??info.Dark },key,data,false);
        }
        static void AtomicWrite(string path,byte[] bytes)
        {
            var tmp=path+".tmp";
            using(var output=File.Create(tmp))
            {
                output.Write(bytes);
                output.Flush(true);
            }
            File.Move(tmp,path,true);
        }
        void Write(Header header,byte[] secret,List<Subject> data,bool resetBackup)
        {
            foreach(var s in data) s.ValidateCompletion();
            var plain=JsonSerializer.SerializeToUtf8Bytes(data);
            var v=new Vault(header,RandomNumberGenerator.GetBytes(12),new byte[16],new byte[plain.Length]);
            using var aes=new AesGcm(secret,16);
            try { aes.Encrypt(v.Nonce,plain,v.Cipher,v.Tag,JsonSerializer.SerializeToUtf8Bytes(header)); }
            finally { CryptographicOperations.ZeroMemory(plain); }
            var bytes=JsonSerializer.SerializeToUtf8Bytes(v);
            if(Exists)
            {
                var old=Current();
                if(!UsingBackup || resetBackup) AtomicWrite(file+".bak",resetBackup?bytes:old);
            }
            else
            {
                if(File.Exists(file)||File.Exists(file+".bak")) throw new IOException("Профиль уже существует.");
                AtomicWrite(file+".bak",bytes);
            }
            AtomicWrite(file,bytes);
            revision=SHA256.HashData(bytes);
            info=header;
            UsingBackup=false;
        }
        public void Lock()
        {
            if(key!=null) CryptographicOperations.ZeroMemory(key);
            key=null;
        }
        public void Dispose() { Lock(); session.Dispose(); }
    }
}
