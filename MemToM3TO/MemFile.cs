using System.Text;
using LegendaryExplorerCore.Compression;

namespace MemToM3TO
{
    /// <summary>
    /// One texture stored in a .mem file
    /// </summary>
    public class MemEntry
    {
        public const uint FileTextureTag = 0x53444446;      // "FDDS"
        public const uint FileMovieTextureTag = 0x53494246; // "FBIS"

        public const uint FlagForceHash = 1;
        public const uint FlagMarkToConvert = 2;

        public uint Tag;
        public string Name;
        public long Offset;
        public long Size;
        public uint TextureFlags;
        public uint Crc;

        public bool IsMovie => Tag == FileMovieTextureTag;
        public bool ForceHash => (TextureFlags & FlagForceHash) != 0;
        public bool MarkToConvert => (TextureFlags & FlagMarkToConvert) != 0;
    }

    /// <summary>
    /// Reader for MassEffectModder .mem texture mod files (format version 3 = Legendary Edition)
    /// </summary>
    public class MemFile
    {
        private const uint TextureModTag = 0x444F4D54; // "TMOD"
        private const int SizeOfChunk = 12;
        private const int SizeOfChunkBlock = 8;
        private const uint DefaultMaxBlockSize = 0x40000;

        public string FilePath { get; }
        public int Version { get; private set; }
        public int GameId { get; private set; }
        public List<MemEntry> Entries { get; } = new();

        /// <summary>True when this .mem was made for a Legendary Edition game</summary>
        public bool IsLegendaryEdition => Version >= 3;

        public MemFile(string path)
        {
            FilePath = path;
            using var fs = File.OpenRead(path);
            using var br = new BinaryReader(fs);

            if (br.ReadUInt32() != TextureModTag)
                throw new InvalidDataException(L.T("err.notMem", Path.GetFileName(path)));
            Version = br.ReadInt32();
            fs.Position = br.ReadInt64();
            GameId = br.ReadInt32();

            int numFiles = br.ReadInt32();
            for (int i = 0; i < numFiles; i++)
            {
                var entry = new MemEntry
                {
                    Tag = br.ReadUInt32(),
                    Name = ReadStringNull(br),
                    Offset = br.ReadInt64(),
                    Size = br.ReadInt64()
                };
                if (Version >= 3)
                    br.ReadUInt64(); // flags, unused
                Entries.Add(entry);
            }

            foreach (var entry in Entries)
            {
                if (entry.Tag != MemEntry.FileTextureTag && entry.Tag != MemEntry.FileMovieTextureTag)
                    continue;
                fs.Position = entry.Offset;
                entry.TextureFlags = br.ReadUInt32();
                entry.Crc = br.ReadUInt32();
            }
        }

        /// <summary>
        /// Reads and decompresses the data (a full .dds file for textures) of an entry
        /// </summary>
        public byte[] ReadEntryData(MemEntry entry)
        {
            using var fs = File.OpenRead(FilePath);
            using var br = new BinaryReader(fs);
            fs.Position = entry.Offset + 8; // skip texture flags + crc

            uint compressedChunkSize = br.ReadUInt32();
            uint uncompressedChunkSize = br.ReadUInt32();
            uint maxBlockSize = br.ReadUInt32();
            uint compType = maxBlockSize & 0xFFFF;
            if ((maxBlockSize & ~0xFFFFu) == 0)
                maxBlockSize = DefaultMaxBlockSize;
            else
                maxBlockSize &= ~0xFFFFu;

            uint blocksCount = (uncompressedChunkSize + maxBlockSize - 1) / maxBlockSize;
            if (compressedChunkSize + SizeOfChunk + SizeOfChunkBlock * blocksCount != entry.Size)
                throw new InvalidDataException(L.T("err.corrupt", entry.Name));

            var blocks = new (uint compressed, uint uncompressed)[blocksCount];
            for (int b = 0; b < blocksCount; b++)
                blocks[b] = (br.ReadUInt32(), br.ReadUInt32());

            var output = new byte[uncompressedChunkSize];
            int outPos = 0;
            foreach (var (compressed, uncompressed) in blocks)
            {
                var src = br.ReadBytes((int)compressed);
                switch (compType)
                {
                    case 2: // Zlib
                        {
                            uint written = Zlib.Decompress(src, output.AsSpan(outPos, (int)uncompressed));
                            if (written != uncompressed)
                                throw new InvalidDataException(L.T("err.decompress", "zlib", entry.Name));
                            break;
                        }
                    case 3: // LZMA
                        {
                            var dst = LZMA.Decompress(src, uncompressed);
                            if (dst == null || dst.Length != uncompressed)
                                throw new InvalidDataException(L.T("err.decompress", "LZMA", entry.Name));
                            Buffer.BlockCopy(dst, 0, output, outPos, (int)uncompressed);
                            break;
                        }
                    default:
                        throw new InvalidDataException(L.T("err.compressionType", compType, entry.Name));
                }
                outPos += (int)uncompressed;
            }
            return output;
        }

        private static string ReadStringNull(BinaryReader br)
        {
            var sb = new StringBuilder();
            byte c;
            while ((c = br.ReadByte()) != 0)
                sb.Append((char)c);
            return sb.ToString();
        }
    }
}
