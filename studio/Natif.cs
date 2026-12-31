using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

static class Natif
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] input, int inSize, byte[] output, int outSize, out int returned, IntPtr overlapped);

    static SafeFileHandle Open(string name) => CreateFile(name, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);

    // Tous ces codes sont en FILE_ANY_ACCESS : la lecture ne demande pas les droits administrateur.
    static byte[] Ioctl(SafeFileHandle h, uint code, int size, byte[] input = null)
    {
        var output = new byte[size];
        return DeviceIoControl(h, code, input, input?.Length ?? 0, output, size, out _, IntPtr.Zero) ? output : null;
    }

    static (int Type, int Disk, int Part)? Number(SafeFileHandle h)
    {
        var b = Ioctl(h, 0x2D1080, 12);   // IOCTL_STORAGE_GET_DEVICE_NUMBER
        return b == null ? null : (BitConverter.ToInt32(b, 0), BitConverter.ToInt32(b, 4), BitConverter.ToInt32(b, 8));
    }

    static string Text(byte[] b, int offset)
    {
        if (offset <= 0 || offset >= b.Length) return "";
        int end = Array.IndexOf(b, (byte)0, offset);
        return Encoding.ASCII.GetString(b, offset, (end < 0 ? b.Length : end) - offset).Trim();
    }

    public static Disk[] Disques()
    {
        var letters = new Dictionary<(int, int), (string Letter, string Fs, bool ReadOnly)>();
        var system = Environment.SystemDirectory[..2];
        int systemDisk = -1;
        foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType is DriveType.Fixed or DriveType.Removable))
        {
            var letter = d.Name[..2];
            using var h = Open(@"\\.\" + letter);
            if (h.IsInvalid || Number(h) is not { } n) continue;
            if (letter == system) systemDisk = n.Disk;
            string fs = "";
            bool readOnly = false;
            try { if (d.IsReady) { fs = d.DriveFormat; readOnly = (new DirectoryInfo(d.Name).Attributes & FileAttributes.ReadOnly) != 0 && d.AvailableFreeSpace == 0; } }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            letters[(n.Disk, n.Part)] = (letter, fs, readOnly);
        }

        var disks = new List<Disk>();
        for (int i = 0; i < 64; i++)
        {
            using var h = Open(@"\\.\PhysicalDrive" + i);
            if (h.IsInvalid) continue;
            var geometry = Ioctl(h, 0x700A0, 256);       // IOCTL_DISK_GET_DRIVE_GEOMETRY_EX
            var layout = Ioctl(h, 0x70050, 48 + 144 * 128); // IOCTL_DISK_GET_DRIVE_LAYOUT_EX
            var property = Ioctl(h, 0x2D1400, 1024, new byte[12]); // IOCTL_STORAGE_QUERY_PROPERTY
            if (geometry == null || layout == null) continue;   // lecteur de cartes vide
            long size = BitConverter.ToInt64(geometry, 24);
            string name = property == null ? "Disque" : (Text(property, BitConverter.ToInt32(property, 12)) + " " + Text(property, BitConverter.ToInt32(property, 16))).Trim();
            string serial = property == null ? "" : Text(property, BitConverter.ToInt32(property, 24));
            int styleCode = BitConverter.ToInt32(layout, 0);
            string style = styleCode == 0 ? "MBR" : styleCode == 1 ? "GPT" : "RAW";
            // Signature MBR ou GUID GPT : distingue deux disques identiques entre la relecture et l'écriture.
            string identity = name + "|" + serial + "|" + size + "|" + Convert.ToHexString(layout, 8, styleCode == 1 ? 16 : 4);
            var parts = new List<(long Offset, Part Part)>();
            for (int p = 0, count = BitConverter.ToInt32(layout, 4); p < count; p++)
            {
                int o = 48 + 144 * p;
                long offset = BitConverter.ToInt64(layout, o + 8), length = BitConverter.ToInt64(layout, o + 16);
                int number = BitConverter.ToInt32(layout, o + 24);
                if (length == 0 || number == 0) continue;
                string type;
                if (style == "GPT")
                {
                    var guid = new Guid(layout.AsSpan(o + 32, 16)).ToString();
                    type = guid switch
                    {
                        "c12a7328-f81f-11d2-ba4b-00a0c93ec93b" => "System",
                        "e3c9e316-0b5c-4db8-817d-f92df00215ae" => "Reserved",
                        "de94bba4-06d1-4d40-a16a-bfd50179d6ac" => "Recovery",
                        "ebd0a0a2-b9e5-4433-87c0-68b6b72699c7" => "Basic",
                        _ => "Unknown"
                    };
                }
                else
                {
                    byte mbr = layout[o + 32];
                    if (mbr is 0x05 or 0x0F) continue;   // conteneur étendu : ses volumes sont listés à part
                    type = mbr switch { 0x07 => "IFS", 0x01 or 0x04 or 0x06 or 0x0E => "FAT16", 0x0B or 0x0C => "FAT32", 0x27 => "Recovery", 0xEF => "Unknown", _ => "Unknown" };
                }
                letters.TryGetValue((i, number), out var v);
                bool active = style == "MBR" && layout[o + 33] != 0;
                bool locked = v.ReadOnly || type is "Reserved" or "Recovery" or "Unknown" || v.Letter == system || i == systemDisk && (type == "System" || active);
                parts.Add((offset, new Part(number, type, v.Letter ?? "", v.Fs ?? "", length, locked)));
            }
            disks.Add(new Disk(i, name, style, size, parts.OrderBy(x => x.Offset).Select(x => x.Part).ToArray(), identity));
        }
        return disks.ToArray();
    }

    [StructLayout(LayoutKind.Sequential)]
    struct StorageType { public int Device; public Guid Vendor; }

    [DllImport("virtdisk.dll", CharSet = CharSet.Unicode)]
    static extern int OpenVirtualDisk(ref StorageType type, string path, int access, int flags, IntPtr parameters, out SafeFileHandle handle);
    [DllImport("virtdisk.dll")]
    static extern int AttachVirtualDisk(SafeFileHandle handle, IntPtr security, int flags, int providerFlags, IntPtr parameters, IntPtr overlapped);
    [DllImport("virtdisk.dll")]
    static extern int DetachVirtualDisk(SafeFileHandle handle, int flags, int providerFlags);
    [DllImport("virtdisk.dll", CharSet = CharSet.Unicode)]
    static extern int GetVirtualDiskPhysicalPath(SafeFileHandle handle, ref int size, StringBuilder path);

    static string CdLetter(int number) => DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.CDRom).Select(d => d.Name[..2]).FirstOrDefault(l =>
    {
        using var h = Open(@"\\.\" + l);
        return !h.IsInvalid && Number(h) is { } n && n.Disk == number;
    });

    // Rend "+X:" si Studio a monté l'ISO (à démonter), "=X:" si elle l'était déjà.
    public static string Iso(string path, bool release)
    {
        var type = new StorageType { Device = 1, Vendor = new Guid("EC984AEC-A0F9-47e9-901F-71415A66345B") };
        int error = OpenVirtualDisk(ref type, path, 0x000D0000, 0, IntPtr.Zero, out var disk);   // ATTACH_RO | DETACH | GET_INFO
        if (error != 0) throw new IOException("Ouverture de l’ISO impossible : " + new Win32Exception(error).Message);
        using (disk)
        {
            if (release) { DetachVirtualDisk(disk, 0, 0); return ""; }
            var buffer = new StringBuilder(260);
            int size = 520;
            bool own = GetVirtualDiskPhysicalPath(disk, ref size, buffer) != 0;
            if (own)
            {
                error = AttachVirtualDisk(disk, IntPtr.Zero, 0x1 | 0x4, 0, IntPtr.Zero, IntPtr.Zero);   // lecture seule, reste monté
                if (error != 0) throw new IOException("Montage de l’ISO impossible : " + new Win32Exception(error).Message + " Ouvrez-la à la main puis choisissez son dossier.");
                buffer.Clear();
                size = 520;
                GetVirtualDiskPhysicalPath(disk, ref size, buffer);
            }
            var digits = new string(buffer.ToString().Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
            for (int i = 0; digits.Length > 0 && i < 50; i++, Thread.Sleep(200))
                if (CdLetter(int.Parse(digits)) is { } letter) return (own ? "+" : "=") + letter;
            if (own) DetachVirtualDisk(disk, 0, 0);
            throw new IOException("L’ISO est montée sans lettre de lecteur.");
        }
    }
}
