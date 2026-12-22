using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace LittleWitch.Framework
{
    public enum SlotStatus { Ok, Missing, Corrupt, VersionMismatch, IoError }

    // 一个槽一个文件。校验覆盖版本和正文，用来检测截断及意外损坏。
    public sealed class SlotStorage
    {
        const int Magic = 0x3153574C;
        const int Header = 8, Digest = 32, MaxBytes = 8 * 1024 * 1024;
        static readonly UTF8Encoding Utf8 = new(false, true);
        readonly string directory;
        readonly int version;

        public SlotStorage(string directory, int version)
        {
            if (version < 1) throw new ArgumentOutOfRangeException(nameof(version));
            this.directory = Path.GetFullPath(directory);
            this.version = version;
        }

        string PathFor(int slot)
        {
            if (slot < 0) throw new ArgumentOutOfRangeException(nameof(slot));
            return Path.Combine(directory, $"slot-{slot}.sav");
        }

        // 写入失败抛出原异常。目标已存在时绝不先删旧档。
        public void Write(int slot, string data)
        {
            var path = PathFor(slot);
            if (Utf8.GetByteCount(data) > MaxBytes) throw new ArgumentOutOfRangeException(nameof(data));
            var payload = Utf8.GetBytes(data);
            using var buffer = new MemoryStream();
            using var writer = new BinaryWriter(buffer, Utf8, true);
            writer.Write(Magic);
            writer.Write(version);
            writer.Write(payload);
            writer.Flush();
            var bytes = buffer.ToArray();
            using var sha = SHA256.Create();
            var digest = sha.ComputeHash(bytes);

            Directory.CreateDirectory(directory);
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Write(digest, 0, digest.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        public SlotStatus Read(int slot, out string data)
        {
            data = null;
            try
            {
                using var file = new FileStream(PathFor(slot), FileMode.Open, FileAccess.Read, FileShare.Read);
                if (file.Length < Header + Digest || file.Length > Header + MaxBytes + Digest)
                    return SlotStatus.Corrupt;
                using var reader = new BinaryReader(file);
                var bytes = reader.ReadBytes((int)file.Length - Digest);
                var digest = reader.ReadBytes(Digest);
                if (digest.Length != Digest) return SlotStatus.Corrupt;
                using var sha = SHA256.Create();
                var actual = sha.ComputeHash(bytes);
                for (int i = 0; i < Digest; ++i)
                    if (actual[i] != digest[i]) return SlotStatus.Corrupt;

                using var header = new BinaryReader(new MemoryStream(bytes));
                if (header.ReadInt32() != Magic) return SlotStatus.Corrupt;
                if (header.ReadInt32() != version) return SlotStatus.VersionMismatch;
                data = Utf8.GetString(bytes, Header, bytes.Length - Header);
                return SlotStatus.Ok;
            }
            catch (FileNotFoundException) { return SlotStatus.Missing; }
            catch (DirectoryNotFoundException) { return SlotStatus.Missing; }
            catch (DecoderFallbackException) { return SlotStatus.Corrupt; }
            catch (IOException) { return SlotStatus.IoError; }
            catch (UnauthorizedAccessException) { return SlotStatus.IoError; }
        }
    }
}
