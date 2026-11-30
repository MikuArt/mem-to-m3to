using System.Reflection;
using System.Text;
using LegendaryExplorerCore.Compression;

namespace MemToM3TO
{
    public class TextureMapPackageEntry
    {
        /// <summary>0-based index into the package's export table</summary>
        public int ExportIndex;
        public int NumMips;
        /// <summary>Path relative to the LE install root, e.g. /Game/ME1/BioGame/CookedPCConsole/BIOA_CRD00.pcc</summary>
        public string PackagePath;
    }

    public class TextureMapEntry
    {
        public string Name;
        public uint Crc;
        public int Width;
        public int Height;
        public byte PixelFormat;
        public byte Type;
        public List<TextureMapPackageEntry> Packages = new();
    }

    /// <summary>
    /// Vanilla texture map of a Legendary Edition game, as shipped with MassEffectModder (mele[1-3]map.bin).
    /// Maps a texture CRC (what .mem files use to identify textures) to the packages/exports containing it.
    /// </summary>
    public class TextureMap
    {
        private const uint MapTag = 0x504D5443; // "CTMP"

        private readonly Dictionary<uint, TextureMapEntry> byCrc = new();

        public int Count => byCrc.Count;

        public TextureMap(int gameNumber)
        {
            var packages = LoadPackageTable(gameNumber);
            var data = ReadResource($"mele{gameNumber}map.bin");
            using var tmp = new BinaryReader(new MemoryStream(data));
            if (tmp.ReadUInt32() != MapTag)
                throw new InvalidDataException(L.T("err.map"));
            int decompressedSize = tmp.ReadInt32();
            int compressedSize = (int)tmp.ReadUInt32();
            var decompressed = LZMA.Decompress(tmp.ReadBytes(compressedSize), (uint)decompressedSize);
            if (decompressed.Length != decompressedSize)
                throw new InvalidDataException(L.T("err.map"));

            using var br = new BinaryReader(new MemoryStream(decompressed));
            br.ReadBytes(8); // tag + version
            uint countTexture = br.ReadUInt32();
            for (uint i = 0; i < countTexture; i++)
            {
                var texture = new TextureMapEntry();
                int len = br.ReadByte();
                texture.Name = Encoding.ASCII.GetString(br.ReadBytes(len));
                texture.Crc = br.ReadUInt32();
                texture.Width = br.ReadInt16();
                texture.Height = br.ReadInt16();
                texture.PixelFormat = br.ReadByte();
                texture.Type = br.ReadByte();
                int countPackages = br.ReadInt16();
                for (int k = 0; k < countPackages; k++)
                {
                    var pkg = new TextureMapPackageEntry { ExportIndex = br.ReadInt32() };
                    br.ReadByte(); // flags (has alpha)
                    pkg.NumMips = br.ReadByte();
                    pkg.PackagePath = packages[br.ReadInt16()];
                    texture.Packages.Add(pkg);
                }
                byCrc.TryAdd(texture.Crc, texture);
            }
        }

        public TextureMapEntry Find(uint crc) => byCrc.TryGetValue(crc, out var entry) ? entry : null;

        private static List<string> LoadPackageTable(int gameNumber)
        {
            var data = ReadResource($"MD5EntriesME{gameNumber}.bin");
            using var tmp = new BinaryReader(new MemoryStream(data));
            tmp.ReadInt32();
            int decompressedSize = tmp.ReadInt32();
            var decompressed = LZMA.Decompress(tmp.ReadBytes(data.Length - 8), (uint)decompressedSize);
            if (decompressed.Length != decompressedSize)
                throw new InvalidDataException(L.T("err.map"));

            using var br = new BinaryReader(new MemoryStream(decompressed));
            int count = br.ReadInt32();
            var packages = new List<string>(count);
            for (int i = 0; i < count; i++)
            {
                var sb = new StringBuilder();
                byte c;
                while ((c = br.ReadByte()) != 0)
                    sb.Append((char)c);
                packages.Add(sb.ToString());
            }
            return packages;
        }

        private static byte[] ReadResource(string fileName)
        {
            var asm = Assembly.GetExecutingAssembly();
            var resName = asm.GetManifestResourceNames().First(n => n.EndsWith("." + fileName, StringComparison.OrdinalIgnoreCase));
            using var stream = asm.GetManifestResourceStream(resName);
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return ms.ToArray();
        }
    }
}
