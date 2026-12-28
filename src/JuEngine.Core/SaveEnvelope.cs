using System.Text;

namespace JuEngine.Core;

// x86: 0x0041D9E0 — Save game
// x86: 0x0041D830 — Load game
// Objects are packed by the caller using the type metadata for the active pack.
public sealed record SaveEnvelope(
    int Slot, int Card, string Pack, int Width, int Height, int Score, int Time,
    int Energy, int Grenades, int Spray, int Bombs, int Cola, int AntiG, int Freeze,
    int CameraX, int CameraY, DateTime Date, int Count,
    byte[] Grid, byte[] Objects, byte[] Preview)
{
    public const int PreviewSize = 217 * 186 * 3;
    private const int HeaderSize = 209;
    private const int PackBytes = 128;

    private static void Require(bool valid)
    {
        if (!valid) throw new InvalidDataException("Invalid BJSV v5 save.");
    }

    private static string FileName(int slot) => $"game0{slot}.sav";

    private void Validate()
    {
        Require(Slot is >= 0 and <= 4 && (uint)Card <= 255);
        Require(Width is > 0 and <= 255 && Height is > 0 and <= 255);
        Require(Pack.Length <= PackBytes && Pack.All(c => c is > '\0' and <= '\xff'));
        Require(CameraX == (short)CameraX && CameraY == (short)CameraY);
        Require((uint)Grenades <= 255 && (uint)Spray <= 255 && (uint)Bombs <= 255);
        Require(Grid.Length == Width * Height * 5 && Preview.Length == PreviewSize);
        Require(Count >= 0 && Objects.Length >= 13L * Count && Objects.Length <= 20L * Count);
        int cursor=0;
        for(int i=0;i<Count;i++){
            Require(cursor+13<=Objects.Length);
            Require(Objects[cursor+11]<Width&&Objects[cursor+12]<Height);
            cursor+=13+SaveProjection.ExtraBytes(Objects[cursor+10]);
        }
        Require(cursor==Objects.Length);
    }

    public byte[] Encode()
    {
        Validate();
        int actors = HeaderSize + Grid.Length;
        int image = checked(actors + Objects.Length);
        byte[] file = new byte[checked(image + PreviewSize)];
        using var output = new BinaryWriter(new MemoryStream(file));
        output.Write("BJSV"u8);
        foreach (int field in new[] {5, file.Length, HeaderSize, actors, image, Score,
            Cola, AntiG, Freeze, Time, Energy, Count})
            output.Write(field);
        output.Write(Encoding.Latin1.GetBytes(FileName(Slot).PadRight(13, '\0')));
        output.Write(Encoding.Latin1.GetBytes(Pack.PadRight(PackBytes, '\0')));
        output.Write((short)CameraX);
        output.Write((short)CameraY);
        output.Write((short)Date.Year);
        foreach (int field in new[] {Date.Month, Date.Day, Date.Hour, Date.Minute, Card,
            Width, Height, Grenades, Spray, Bombs})
            output.Write((byte)field);

        // Only the four layer IDs use the empty-tile marker. Preserve the fifth byte.
        for (int i = 0; i < Grid.Length; i++)
            file[HeaderSize + i] = i % 5 < 4 && Grid[i] > 96 ? byte.MaxValue : Grid[i];
        Objects.CopyTo(file, actors);
        Preview.CopyTo(file, image);
        return file;
    }

    public static SaveEnvelope Decode(byte[] bytes)
    {
        Require(bytes.Length >= HeaderSize + PreviewSize);
        using var input = new BinaryReader(new MemoryStream(bytes, false));
        Require(input.ReadBytes(4).AsSpan().SequenceEqual("BJSV"u8) && input.ReadInt32() == 5);
        Require(input.ReadInt32() == bytes.Length && input.ReadInt32() == HeaderSize);
        int actors = input.ReadInt32(), image = input.ReadInt32();
        Require(image == bytes.Length - PreviewSize && actors >= HeaderSize && actors <= image);
        int score = input.ReadInt32(), cola = input.ReadInt32(), antiG = input.ReadInt32();
        int freeze = input.ReadInt32(), time = input.ReadInt32(), energy = input.ReadInt32();
        int count = input.ReadInt32();
        string TextField(int size)
        {
            string value = Encoding.Latin1.GetString(input.ReadBytes(size));
            int end = value.IndexOf('\0');
            return end < 0 ? value : value[..end];
        }
        string name = TextField(13), pack = TextField(PackBytes);
        Require(name.Length == 10 && name[5] is >= '0' and <= '4');
        int slot = name[5] - '0';
        Require(name == FileName(slot));
        int x = input.ReadInt16(), y = input.ReadInt16();
        DateTime date;
        try
        {
            date = new DateTime(input.ReadUInt16(), input.ReadByte(), input.ReadByte(),
                input.ReadByte(), input.ReadByte(), 0);
        }
        catch (ArgumentOutOfRangeException error)
        {
            throw new InvalidDataException("Invalid BJSV timestamp.", error);
        }
        int card = input.ReadByte(), width = input.ReadByte(), height = input.ReadByte();
        Require(actors == HeaderSize + 5 * width * height);
        var save = new SaveEnvelope(slot, card, pack, width, height, score, time, energy,
            input.ReadByte(), input.ReadByte(), input.ReadByte(), cola, antiG, freeze,
            x, y, date, count, bytes[HeaderSize..actors], bytes[actors..image], bytes[image..]);
        save.Validate();
        for (int i = 0; i < save.Grid.Length; i++)
            Require(i % 5 == 4 || save.Grid[i] is <= 96 or 255);
        return save;
    }
}
