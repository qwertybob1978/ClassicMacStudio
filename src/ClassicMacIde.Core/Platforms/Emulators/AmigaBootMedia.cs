using System.Buffers.Binary;
using System.Text;

namespace ClassicMacIde.Core.Platforms.Emulators;

/// <summary>
/// Original (no Commodore/Cloanto data) Amiga media generated for the Build &amp; Run of an Amiga project: a minimal
/// bootable OFS floppy (<see cref="CreateBootDisk"/>) for Kickstart 1.3 machines, which cannot boot from a mounted
/// folder, and a Workbench tool icon (<see cref="CreateToolIcon"/>) so the program shows up in a drawer.
/// </summary>
public static class AmigaBootMedia
{
    private const int BlockSize = 512;
    private const int Blocks = 1760;          // 880 KB double density disk
    private const int RootBlock = 880;
    private const int BitmapBlock = 881;
    private const int HashSize = 72;
    private const int DataBytes = 488;        // OFS data block payload
    private const int AmigaDays = 17900;      // fixed date (deterministic output)

    /// <summary>The startup script of the generated run media; <paramref name="deviceName"/> is the mounted program folder.</summary>
    public static string StartupSequence(string programName, string deviceName = "DH1") =>
        $"{deviceName}:{programName}\n";

    /// <summary>
    /// A bootable 880 KB OFS disk holding the given files (paths use '/', one directory level such as "s/Startup-Sequence").
    /// The boot block only starts dos.library, so Kickstart 1.3 runs the disk's own startup script.
    /// </summary>
    public static byte[] CreateBootDisk(string volumeName, IReadOnlyDictionary<string, byte[]> files)
    {
        var image = new byte[Blocks * BlockSize];
        var next = 882;
        var used = new HashSet<int> { 0, 1, RootBlock, BitmapBlock };
        int Allocate()
        {
            for (var index = 0; index < Blocks; index++)
            {
                var block = next;
                next = (next + 1) % Blocks;
                if (used.Add(block))
                {
                    return block;
                }
            }

            throw new InvalidOperationException("The generated Amiga floppy is full.");
        }

        Span<byte> Block(int index) => image.AsSpan(index * BlockSize, BlockSize);

        // Boot block: "DOS\0", checksum, root block, code that starts dos.library (FindResident + RT_INIT).
        var boot = Block(0);
        boot[0] = (byte)'D';
        boot[1] = (byte)'O';
        boot[2] = (byte)'S';
        BinaryPrimitives.WriteInt32BigEndian(boot[8..], RootBlock);
        byte[] code =
        [
            0x43, 0xFA, 0x00, 0x18,       // lea dosname(pc),a1
            0x4E, 0xAE, 0xFF, 0xA0,       // jsr FindResident(a6)
            0x4A, 0x80,                   // tst.l d0
            0x67, 0x0A,                   // beq.s fail
            0x20, 0x40,                   // movea.l d0,a0
            0x20, 0x68, 0x00, 0x16,       // movea.l RT_INIT(a0),a0
            0x70, 0x00,                   // moveq #0,d0
            0x4E, 0x75,                   // rts
            0x70, 0xFF,                   // fail: moveq #-1,d0
            0x4E, 0x75,                   // rts
            .. "dos.library\0"u8.ToArray(),
        ];
        code.CopyTo(boot[12..]);
        BinaryPrimitives.WriteUInt32BigEndian(boot[4..], BootChecksum(image.AsSpan(0, 1024)));

        var rootHash = new int[HashSize];
        var directories = new Dictionary<string, (int Block, int[] Hash)>(StringComparer.OrdinalIgnoreCase);

        // Directories first, then files.
        foreach (var path in files.Keys.OrderBy(path => path, StringComparer.Ordinal))
        {
            var parts = path.Split('/');
            var parentBlock = RootBlock;
            var parentHash = rootHash;
            if (parts.Length == 2 && !directories.ContainsKey(parts[0]))
            {
                var directoryBlock = Allocate();
                directories[parts[0]] = (directoryBlock, new int[HashSize]);
                Link(rootHash, parts[0], directoryBlock, image);
            }

            if (parts.Length == 2)
            {
                (parentBlock, parentHash) = directories[parts[0]];
            }

            var name = parts[^1];
            var content = files[path];
            var dataBlocks = new List<int>();
            for (var offset = 0; offset < Math.Max(content.Length, 1); offset += DataBytes)
            {
                if (content.Length == 0)
                {
                    break;
                }

                dataBlocks.Add(Allocate());
            }

            var header = Allocate();
            for (var index = 0; index < dataBlocks.Count; index++)
            {
                var data = Block(dataBlocks[index]);
                var length = Math.Min(DataBytes, content.Length - index * DataBytes);
                Put(data, 0, 8);
                Put(data, 1, header);
                Put(data, 2, index + 1);
                Put(data, 3, length);
                Put(data, 4, index + 1 < dataBlocks.Count ? dataBlocks[index + 1] : 0);
                content.AsSpan(index * DataBytes, length).CopyTo(data[24..]);
                Checksum(data, 5);
            }

            var block = Block(header);
            Put(block, 0, 2);
            Put(block, 1, header);
            Put(block, 2, Math.Min(dataBlocks.Count, HashSize));
            Put(block, 4, dataBlocks.Count > 0 ? dataBlocks[0] : 0);
            for (var index = 0; index < Math.Min(dataBlocks.Count, HashSize); index++)
            {
                Put(block, 77 - index, dataBlocks[index]);
            }

            Put(block, 80, 0);                       // protection: all permitted
            Put(block, 81, content.Length);
            Stamp(block, 105);
            PutName(block, name);
            Put(block, 125, parentBlock);
            Put(block, 127, -3);
            Link(parentHash, name, header, image);

            var previous = header;
            for (var offset = HashSize; offset < dataBlocks.Count; offset += HashSize)
            {
                var extensionNumber = Allocate();
                var previousBlock = Block(previous);
                Put(previousBlock, 126, extensionNumber);
                Checksum(previousBlock, 5);

                var extension = Block(extensionNumber);
                var count = Math.Min(HashSize, dataBlocks.Count - offset);
                Put(extension, 0, 16);                // File list block.
                Put(extension, 1, extensionNumber);
                Put(extension, 2, count);
                Put(extension, 125, header);          // Owning file header.
                Put(extension, 127, -3);
                for (var index = 0; index < count; index++)
                {
                    Put(extension, 77 - index, dataBlocks[offset + index]);
                }
                previous = extensionNumber;
            }

            Checksum(block, 5);
            if (previous != header)
            {
                Checksum(Block(previous), 5);
            }
        }

        foreach (var (directoryBlock, hash) in directories.Values)
        {
            var block = Block(directoryBlock);
            Put(block, 0, 2);
            Put(block, 1, directoryBlock);
            for (var index = 0; index < HashSize; index++)
            {
                Put(block, 6 + index, hash[index]);
            }

            Stamp(block, 105);
            var directoryName = directories.First(pair => pair.Value.Block == directoryBlock).Key;
            PutName(block, directoryName);
            Put(block, 125, RootBlock);
            Put(block, 127, 2);
            Checksum(block, 5);
        }

        var root = Block(RootBlock);
        Put(root, 0, 2);
        Put(root, 3, HashSize);
        for (var index = 0; index < HashSize; index++)
        {
            Put(root, 6 + index, rootHash[index]);
        }

        Put(root, 78, -1);
        Put(root, 79, BitmapBlock);
        Stamp(root, 105);
        PutName(root, volumeName);
        Stamp(root, 118);
        Stamp(root, 121);
        Put(root, 127, 1);
        Checksum(root, 5);

        // Bitmap: a set bit marks a free block (bit 0 of the first long after the checksum is block 2).
        var bitmap = Block(BitmapBlock);
        for (var blockNumber = 2; blockNumber < Blocks; blockNumber++)
        {
            if (!used.Contains(blockNumber) && blockNumber != RootBlock && blockNumber != BitmapBlock)
            {
                var bit = blockNumber - 2;
                var offset = 4 + bit / 32 * 4;
                BinaryPrimitives.WriteUInt32BigEndian(bitmap[offset..], BinaryPrimitives.ReadUInt32BigEndian(bitmap[offset..]) | 1u << bit % 32);
            }
        }

        Checksum(bitmap, 0);
        return image;
    }

    private static void Put(Span<byte> block, int index, int value) => BinaryPrimitives.WriteInt32BigEndian(block[(index * 4)..], value);

    private static void Stamp(Span<byte> block, int index)
    {
        Put(block, index, AmigaDays);
        Put(block, index + 1, 600);
        Put(block, index + 2, 0);
    }

    private static void PutName(Span<byte> block, string name)
    {
        var bytes = Encoding.Latin1.GetBytes(name.Length > 30 ? name[..30] : name);
        block[432] = (byte)bytes.Length;
        bytes.CopyTo(block[433..]);
    }

    private static void Checksum(Span<byte> block, int index)
    {
        Put(block, index, 0);
        uint sum = 0;
        for (var offset = 0; offset < BlockSize; offset += 4)
        {
            sum += BinaryPrimitives.ReadUInt32BigEndian(block[offset..]);
        }

        BinaryPrimitives.WriteUInt32BigEndian(block[(index * 4)..], 0u - sum);
    }

    private static uint BootChecksum(ReadOnlySpan<byte> bootBlocks)
    {
        uint sum = 0;
        for (var offset = 0; offset < bootBlocks.Length; offset += 4)
        {
            var before = sum;
            sum += offset == 4 ? 0 : BinaryPrimitives.ReadUInt32BigEndian(bootBlocks[offset..]);
            if (sum < before)
            {
                sum++;
            }
        }

        return ~sum;
    }

    private static int Hash(string name)
    {
        uint hash = (uint)name.Length;
        foreach (var character in name)
        {
            hash = (hash * 13 + char.ToUpperInvariant(character)) & 0x7FF;
        }

        return (int)(hash % HashSize);
    }

    /// <summary>Inserts a block into a hash table; colliding names chain through the entry's hash_chain long.</summary>
    private static void Link(int[] table, string name, int block, byte[] image)
    {
        var slot = Hash(name);
        var existing = table[slot];
        table[slot] = block;
        if (existing != 0)
        {
            // The new header is written later; remember the chain by writing it into the (still zero) hash_chain now.
            BinaryPrimitives.WriteInt32BigEndian(image.AsSpan(block * BlockSize + 124 * 4), existing);
        }
    }

    /// <summary>
    /// A Workbench tool icon (DiskObject, WBTOOL): a 2-bitplane 32 x 20 image with a framed play triangle, drawn with
    /// colors 1 and 3 so it reads on the Workbench 1.x and 2.x+ palettes. No default tool, no tool types.
    /// </summary>
    public static byte[] CreateToolIcon()
    {
        const int width = 32;
        const int height = 20;
        const int depth = 2;
        var rowBytes = (width + 15) / 16 * 2;
        var planeSize = rowBytes * height;
        var stream = new MemoryStream();
        void Word(int value) { Span<byte> buffer = stackalloc byte[2]; BinaryPrimitives.WriteUInt16BigEndian(buffer, (ushort)value); stream.Write(buffer); }
        void Long(long value) { Span<byte> buffer = stackalloc byte[4]; BinaryPrimitives.WriteUInt32BigEndian(buffer, (uint)value); stream.Write(buffer); }

        Word(0xE310);                 // do_Magic
        Word(1);                      // do_Version
        // Gadget
        Long(0);                      // NextGadget
        Word(0); Word(0);             // LeftEdge, TopEdge
        Word(width); Word(height);
        Word(0x0005);                 // GFLG_GADGIMAGE | box highlight
        Word(0x0003);                 // GACT_RELVERIFY | GACT_IMMEDIATE
        Word(0x0001);                 // GTYP_BOOLGADGET
        Long(1);                      // GadgetRender (non-zero: an Image follows)
        Long(0); Long(0); Long(0); Long(0);   // SelectRender, GadgetText, MutualExclude, SpecialInfo
        Word(0);                      // GadgetID
        Long(1);                      // UserData (OS 2.0 style icon)
        stream.WriteByte(3);          // do_Type = WBTOOL
        stream.WriteByte(0);
        Long(0);                      // do_DefaultTool
        Long(0);                      // do_ToolTypes
        Long(0x80000000);             // do_CurrentX = NO_ICON_POSITION
        Long(0x80000000);             // do_CurrentY
        Long(0);                      // do_DrawerData
        Long(0);                      // do_ToolWindow
        Long(4096);                   // do_StackSize
        // Image
        Word(0); Word(0); Word(width); Word(height); Word(depth);
        Long(1);                      // ImageData (non-zero: planes follow)
        stream.WriteByte(3);          // PlanePick
        stream.WriteByte(0);          // PlaneOnOff
        Long(0);                      // NextImage

        var planes = new byte[depth][];
        for (var plane = 0; plane < depth; plane++)
        {
            planes[plane] = new byte[planeSize];
        }

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var color = IconColor(x, y, width, height);
                for (var plane = 0; plane < depth; plane++)
                {
                    if ((color >> plane & 1) != 0)
                    {
                        planes[plane][y * rowBytes + x / 8] |= (byte)(0x80 >> x % 8);
                    }
                }
            }
        }

        foreach (var plane in planes)
        {
            stream.Write(plane);
        }

        return stream.ToArray();
    }

    private static int IconColor(int x, int y, int width, int height)
    {
        if (x == 0 || y == 0 || x == width - 1 || y == height - 1)
        {
            return 1;                                           // frame
        }

        // Play triangle (color 3): widest at the left, a point on the right.
        var mid = height / 2;
        var reach = mid - 3 - Math.Abs(y - mid);
        return reach >= 0 && x >= 11 && x <= 11 + reach * 2 + 1 ? 3 : 0;
    }
}
