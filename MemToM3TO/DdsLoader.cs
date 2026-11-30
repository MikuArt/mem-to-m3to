using LegendaryExplorerCore.Textures;
using Image = LegendaryExplorerCore.Textures.Image;

namespace MemToM3TO
{
    /// <summary>
    /// Loads the .dds files stored in .mem files. LegendaryExplorerCore cannot read DDS files with a DX10 header,
    /// which MassEffectModder uses for BC5, BC7 and RGBA textures, so those are read here.
    /// </summary>
    public static class DdsLoader
    {
        private const uint DDS_TAG = 0x20534444;
        private const uint DDPF_FOURCC = 0x4;
        private const uint FOURCC_DX10 = 0x30315844;
        private const int HeaderSize = 4 + 124;     // magic + DDS_HEADER
        private const int Dx10HeaderSize = 20;      // DDS_HEADER_DXT10

        // DXGI formats MassEffectModder can write
        private const uint DXGI_R8G8B8A8_UNORM = 28;
        private const uint DXGI_R8_UNORM = 61;
        private const uint DXGI_BC1_UNORM = 71;
        private const uint DXGI_BC2_UNORM = 74;
        private const uint DXGI_BC3_UNORM = 77;
        private const uint DXGI_BC5_UNORM = 83;
        private const uint DXGI_BC7_UNORM = 98;

        public static Image Load(byte[] dds)
        {
            if (dds.Length < HeaderSize || BitConverter.ToUInt32(dds, 0) != DDS_TAG)
                throw new InvalidDataException(L.T("err.dds"));

            uint pfFlags = BitConverter.ToUInt32(dds, 80);
            uint fourCC = BitConverter.ToUInt32(dds, 84);
            if ((pfFlags & DDPF_FOURCC) == 0 || fourCC != FOURCC_DX10)
                return new Image(dds, Image.ImageFormat.DDS);

            int height = BitConverter.ToInt32(dds, 12);
            int width = BitConverter.ToInt32(dds, 16);
            int mipCount = Math.Max(1, BitConverter.ToInt32(dds, 28));
            uint dxgiFormat = BitConverter.ToUInt32(dds, HeaderSize);

            var (format, swizzleRgba) = dxgiFormat switch
            {
                DXGI_BC1_UNORM => (PixelFormat.DXT1, false),
                DXGI_BC2_UNORM => (PixelFormat.DXT3, false),
                DXGI_BC3_UNORM => (PixelFormat.DXT5, false),
                DXGI_BC5_UNORM => (PixelFormat.BC5, false),
                DXGI_BC7_UNORM => (PixelFormat.BC7, false),
                DXGI_R8_UNORM => (PixelFormat.G8, false),
                DXGI_R8G8B8A8_UNORM => (PixelFormat.ARGB, true),
                _ => throw new NotSupportedException(L.T("err.ddsFormat", dxgiFormat))
            };
            bool blockCompressed = format is PixelFormat.DXT1 or PixelFormat.DXT3 or PixelFormat.DXT5 or PixelFormat.BC5 or PixelFormat.BC7;

            var mips = new List<MipMap>();
            int pos = HeaderSize + Dx10HeaderSize;
            for (int i = 0; i < mipCount; i++)
            {
                int origW = Math.Max(1, width >> i);
                int origH = Math.Max(1, height >> i);
                int w = blockCompressed ? Math.Max(4, origW) : origW;
                int h = blockCompressed ? Math.Max(4, origH) : origH;
                int size = MipMap.getBufferSize(w, h, format);
                if (pos + size > dds.Length)
                    throw new InvalidDataException(L.T("err.ddsTruncated"));

                var data = dds.AsSpan(pos, size).ToArray();
                pos += size;
                if (swizzleRgba)
                {
                    // R8G8B8A8 -> B8G8R8A8 (memory layout of the engine's ARGB)
                    for (int p = 0; p < data.Length; p += 4)
                        (data[p], data[p + 2]) = (data[p + 2], data[p]);
                }
                mips.Add(new MipMap(data, origW, origH, format));
            }
            return new Image(mips, format);
        }
    }
}
