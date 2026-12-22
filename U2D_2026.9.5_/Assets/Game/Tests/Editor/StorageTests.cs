using System;
using System.IO;
using LittleWitch.Framework;
using NUnit.Framework;

namespace LittleWitch.Tests
{
    public class StorageTests
    {
        string directory;
        SlotStorage storage;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "LittleWitchTests-" + Guid.NewGuid().ToString("N"));
            storage = new SlotStorage(directory, 1);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        [Test]
        public void MissingSlotDoesNotCreateAnything()
        {
            Assert.AreEqual(SlotStatus.Missing, storage.Read(0, out var data));
            Assert.IsNull(data);
            Assert.IsFalse(Directory.Exists(directory));
            Assert.Throws<ArgumentOutOfRangeException>(() => storage.Write(-1, "invalid"));
        }

        [Test]
        public void ReplacingOneSlotLeavesOtherSlotsAndNoTemporaryFiles()
        {
            storage.Write(1, "old");
            storage.Write(2, "蘑菇");
            storage.Write(1, "新进度");
            Assert.AreEqual(SlotStatus.Ok, storage.Read(1, out var one));
            Assert.AreEqual("新进度", one);
            Assert.AreEqual(SlotStatus.Ok, storage.Read(2, out var two));
            Assert.AreEqual("蘑菇", two);
            Assert.AreEqual(2, Directory.GetFiles(directory).Length);
        }

        [Test]
        public void VersionMismatchPreservesOriginalSlot()
        {
            storage.Write(3, "old");
            var newer = new SlotStorage(directory, 2);
            Assert.AreEqual(SlotStatus.VersionMismatch, newer.Read(3, out var data));
            Assert.IsNull(data);
            Assert.AreEqual(SlotStatus.Ok, storage.Read(3, out var original));
            Assert.AreEqual("old", original);
        }

        [Test]
        public void TruncatedOrModifiedFileIsReportedWithoutBeingOverwritten()
        {
            storage.Write(1, "intact");
            var file = Directory.GetFiles(directory)[0];
            var bytes = File.ReadAllBytes(file);
            bytes[8] ^= 1;
            File.WriteAllBytes(file, bytes);
            Assert.AreEqual(SlotStatus.Corrupt, storage.Read(1, out var data));
            Assert.IsNull(data);
            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(file));
            File.WriteAllBytes(file, new byte[] { 1, 2 });
            Assert.AreEqual(SlotStatus.Corrupt, storage.Read(1, out _));
        }

        [Test]
        public void FailedReplaceKeepsLastGoodFileAndRemovesStage()
        {
            storage.Write(1, "original");
            var path = Directory.GetFiles(directory)[0];
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.AreEqual(SlotStatus.IoError, storage.Read(1, out _));
                Assert.Catch<IOException>(() => storage.Write(1, "blocked"));
            }
            Assert.AreEqual(1, Directory.GetFiles(directory).Length);
            Assert.AreEqual(SlotStatus.Ok, storage.Read(1, out var text));
            Assert.AreEqual("original", text);
        }
    }
}
