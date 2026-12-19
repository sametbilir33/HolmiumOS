using System;
using System.Text;
using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class File : ICommand
    {
        public string Name => "file";
        public string Description => "Dosya türünü ve biçimini bayt imzalarından belirler.";

        private sealed class Signature
        {
            public byte[] Magic { get; }
            public string Type { get; }
            public int Offset { get; }

            public Signature(string hex, string type, int offset = 0)
            {
                Magic = Convert.FromHexString(hex);
                Type = type;
                Offset = offset;
            }
        }

        private static readonly Signature[] Signatures =
        {
            new("255044462D", "PDF document"),
            new("89504E470D0A1A0A", "PNG image"),
            new("FFD8FF", "JPEG image"),
            new("474946383761", "GIF87a image"),
            new("474946383961", "GIF89a image"),
            new("424D", "BMP image"),
            new("49492A00", "TIFF image (little-endian)"),
            new("4D4D002A", "TIFF image (big-endian)"),
            new("49492B00", "BigTIFF image (little-endian)"),
            new("4D4D002B", "BigTIFF image (big-endian)"),
            new("00000100", "ICO image"),
            new("00000200", "CUR cursor"),
            new("38425053", "Adobe Photoshop document"),
            new("0000000C6A5020200D0A870A", "JPEG 2000 image"),
            new("0000000C6A5020200D0A870A", "JP2 image"),
            new("0000000C6A5020200D0A870A", "JPEG 2000 container"),
            new("52494646", "RIFF container"),
            new("66747970", "ISO Base Media container", 4),
            new("1A45DFA3", "EBML container"),
            new("000001BA", "MPEG program stream"),
            new("000001B3", "MPEG video"),
            new("464C56", "Flash video"),
            new("465753", "Shockwave Flash"),
            new("435753", "Compressed Shockwave Flash"),
            new("5A5753", "LZMA Shockwave Flash"),
            new("4F676753", "Ogg container"),
            new("1A45DFA3", "Matroska/WebM container"),
            new("494433", "MP3 audio"),
            new("FFFB", "MP3 audio"),
            new("FFF3", "MP3 audio"),
            new("FFF2", "MP3 audio"),
            new("FFE3", "MP3 audio"),
            new("664C6143", "FLAC audio"),
            new("4D546864", "MIDI audio"),
            new("52494646", "RIFF audio/video"),
            new("4D414320", "Monkey's Audio"),
            new("7776706B", "WavPack audio"),
            new("4D50342A", "MPEG-4 audio"),
            new("43524155", "Android OTA package"),
            new("00000001", "MPEG-2 transport stream"),
            new("1F8B", "GZIP compressed data"),
            new("425A68", "BZIP2 compressed data"),
            new("FD377A585A00", "XZ compressed data"),
            new("28B52FFD", "Zstandard compressed data"),
            new("04224D18", "LZ4 compressed data"),
            new("894C5A4F", "LZO compressed data"),
            new("377ABCAF271C", "7-Zip archive"),
            new("526172211A0700", "RAR archive v1.5"),
            new("526172211A070100", "RAR archive v5"),
            new("504B0304", "ZIP archive"),
            new("504B0506", "Empty ZIP archive"),
            new("504B0708", "Spanned ZIP archive"),
            new("1F9D", "Compress archive"),
            new("1FA0", "Compress archive"),
            new("535A4444", "Microsoft SZDD compressed file"),
            new("4D534346", "Microsoft CAB archive"),
            new("2172617263683E0A", "Unix AR archive"),
            new("303730373031", "CPIO archive"),
            new("303730373032", "CPIO CRC archive"),
            new("303730373037", "Old CPIO archive"),
            new("58415221", "XAR archive"),
            new("4D535750", "Windows Installer package"),
            new("4D5A", "DOS/Windows executable"),
            new("7F454C46", "ELF executable"),
            new("CAFEBABE", "Java class or Mach-O universal binary"),
            new("CEFAEDFE", "Mach-O executable"),
            new("FEEDFACE", "Mach-O executable"),
            new("CFFAEDFE", "Mach-O 64-bit executable"),
            new("FEEDFACF", "Mach-O 64-bit executable"),
            new("BEBAFECA", "Mach-O universal binary"),
            new("CFFAEDFE", "Mach-O 64-bit executable"),
            new("0061736D", "WebAssembly module"),
            new("ACED0005", "Java serialized object"),
            new("504B0304", "Java JAR or ZIP archive"),
            new("53514C69746520666F726D6174203300", "SQLite database"),
            new("53514C69746520666F726D6174203300", "SQLite 3 database"),
            new("4F54544F", "OpenType font"),
            new("774F4646", "WOFF font"),
            new("774F4632", "WOFF2 font"),
            new("74746366", "TrueType font collection"),
            new("00010000", "TrueType font"),
            new("00000100", "Windows icon"),
            new("00000200", "Windows cursor"),
            new("00000000", "Generic binary data"),
            new("4E45531A", "Nintendo NES ROM"),
            new("53454741", "Sega ROM"),
            new("4449434D", "DICOM medical image", 128),
            new("61637370", "ICC color profile", 36),
            new("7573746172", "TAR archive", 257),
            new("68737173", "SquashFS filesystem"),
            new("4C554B53BABE", "LUKS encrypted volume"),
            new("4C554B53B ABE", "LUKS encrypted volume"),
            new("4546492050415254", "GPT partition table"),
            new("49545346", "Microsoft Compiled HTML Help"),
            new("424F4F4B4D4F4249", "Mobipocket ebook"),
            new("45425542", "EPUB container"),
            new("53494D504C4520203D", "FITS astronomical data"),
            new("4F626A01", "Apache Avro data"),
            new("4152524F5731", "Apache Arrow data"),
            new("50415231", "Apache Parquet data"),
            new("4F5243", "Apache ORC data"),
            new("4D41544C414220352E30204D41542D66696C65", "MATLAB MAT file"),
            new("424C454E444552", "Blender project"),
            new("56494D43727970747E", "Vim encrypted file"),
            new("43524155", "Android OTA file"),
            new("414E44524F494421", "Android boot image"),
            new("4344303031", "ISO 9660 filesystem", 32769),
            new("4E54465320202020", "NTFS boot sector", 3),
            new("455854", "EXT filesystem"),
            new("5245495345524653", "ReiserFS filesystem"),
            new("4254524653", "Btrfs filesystem"),
            new("58465342", "XFS filesystem"),
            new("534F4C4944", "Solid archive"),
            new("43555348", "Windows icon cache"),
            new("D0CF11E0A1B11AE1", "Microsoft Compound Document"),
            new("AC9BA54A", "QuarkXPress document"),
            new("D7CDC69A", "Windows Metafile"),
            new("25215053", "PostScript document"),
            new("7B5C727466", "Rich Text Format"),
            new("3C3F786D6C", "XML document"),
            new("3C21444F43545950452068746D6C", "HTML document"),
            new("3C68746D6C", "HTML document"),
            new("3C737667", "SVG image"),
            new("00000000", "Binary data")
        };

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0) { VfsCommand.Error(context, "Usage: file path..."); return 1; }

            int result = 0;

            foreach (string arg in args)
            {
                try
                {
                    string path = context.ResolvePath(arg);

                    if (FileSystemManager.DirectoryExists(path))
                    {
                        VfsCommand.Write(context, $"{arg}: directory\n");
                        continue;
                    }

                    if (!FileSystemManager.FileExists(path))
                        throw new FileNotFoundException("File not found.", path);

                    byte[] data = FileSystemManager.ReadBytes(path);
                    VfsCommand.Write(context, $"{arg}: {DetectType(data)}\n");
                }
                catch (Exception ex)
                {
                    VfsCommand.Error(context, $"file: {arg}: {ex.Message}");
                    result = 1;
                }
            }

            return result;
        }

        private static string DetectType(byte[] data)
        {
            if (data.Length == 0)
                return "empty";

            if (IsZip(data))
                return DetectZip(data);

            if (IsRiff(data))
                return DetectRiff(data);

            if (IsIsoBmff(data))
                return DetectIsoBmff(data);

            if (IsEbml(data))
                return DetectEbml(data);

            for (int i = 0; i < Signatures.Length; i++)
            {
                Signature signature = Signatures[i];

                if (Matches(data, signature.Magic, signature.Offset))
                {
                    if (signature.Type == "Generic binary data")
                        continue;

                    return signature.Type;
                }
            }

            if (IsSvg(data)) return "SVG vector image";
            if (IsXml(data)) return "XML document";
            if (IsHtml(data)) return "HTML document";
            if (IsJson(data)) return "JSON document";
            if (IsUtf8Text(data)) return "UTF-8 text";
            if (IsUtf16Text(data)) return "UTF-16 text";

            return "data";
        }

        private static bool Matches(byte[] data, byte[] magic, int offset = 0)
        {
            if (offset < 0 || data.Length < offset + magic.Length)
                return false;

            for (int i = 0; i < magic.Length; i++)
                if (data[offset + i] != magic[i])
                    return false;

            return true;
        }

        private static bool IsZip(byte[] data)
        {
            return Matches(data, new byte[] { 0x50, 0x4B, 0x03, 0x04 }) ||
                   Matches(data, new byte[] { 0x50, 0x4B, 0x05, 0x06 }) ||
                   Matches(data, new byte[] { 0x50, 0x4B, 0x07, 0x08 });
        }

        private static string DetectZip(byte[] data)
        {
            string content = Encoding.Latin1.GetString(data);

            if (content.Contains("word/document.xml")) return "Microsoft Word DOCX document";
            if (content.Contains("xl/workbook.xml")) return "Microsoft Excel XLSX spreadsheet";
            if (content.Contains("ppt/presentation.xml")) return "Microsoft PowerPoint PPTX presentation";
            if (content.Contains("META-INF/container.xml")) return "EPUB ebook";
            if (content.Contains("application/vnd.oasis.opendocument.text")) return "OpenDocument text";
            if (content.Contains("application/vnd.oasis.opendocument.spreadsheet")) return "OpenDocument spreadsheet";
            if (content.Contains("application/vnd.oasis.opendocument.presentation")) return "OpenDocument presentation";
            if (content.Contains("AndroidManifest.xml")) return "Android APK package";

            return "ZIP archive";
        }

        private static bool IsRiff(byte[] data)
        {
            return Matches(data, Encoding.ASCII.GetBytes("RIFF"));
        }

        private static string DetectRiff(byte[] data)
        {
            if (At(data, 8, "WEBP")) return "WebP image";
            if (At(data, 8, "WAVE")) return "WAV audio";
            if (At(data, 8, "AVI ")) return "AVI video";
            if (At(data, 8, "ACON")) return "Animated cursor";
            if (At(data, 8, "RMID")) return "RIFF MIDI";
            if (At(data, 8, "CDDA")) return "CD audio";
            return "RIFF multimedia container";
        }

        private static bool IsIsoBmff(byte[] data)
        {
            return data.Length >= 12 && At(data, 4, "ftyp");
        }

        private static string DetectIsoBmff(byte[] data)
        {
            string brand = Encoding.ASCII.GetString(data, 8, 4);

            switch (brand)
            {
                case "avif":
                case "avis": return "AVIF image";
                case "heic":
                case "heix":
                case "hevc":
                case "mif1":
                case "msf1": return "HEIF/HEIC image";
                case "M4A ":
                case "M4B ": return "MPEG-4 audio";
                case "qt  ": return "QuickTime video";
                case "3gp4":
                case "3gp5":
                case "3gp6": return "3GPP video";
                case "isom":
                case "iso2":
                case "mp41":
                case "mp42":
                case "MSNV": return "MP4 video";
                default: return "ISO Base Media file";
            }
        }

        private static bool IsEbml(byte[] data)
        {
            return Matches(data, new byte[] { 0x1A, 0x45, 0xDF, 0xA3 });
        }

        private static string DetectEbml(byte[] data)
        {
            if (Contains(data, "webm")) return "WebM video";
            if (Contains(data, "matroska")) return "Matroska video";
            return "EBML document";
        }

        private static bool At(byte[] data, int offset, string value)
        {
            return Matches(data, Encoding.ASCII.GetBytes(value), offset);
        }

        private static bool Contains(byte[] data, string value)
        {
            byte[] pattern = Encoding.ASCII.GetBytes(value);

            for (int i = 0; i <= data.Length - pattern.Length; i++)
            {
                bool match = true;

                for (int j = 0; j < pattern.Length; j++)
                {
                    if (data[i + j] != pattern[j])
                    {
                        match = false;
                        break;
                    }
                }

                if (match) return true;
            }

            return false;
        }

        private static bool IsSvg(byte[] data)
        {
            string text = GetBeginning(data);
            return text.Contains("<svg", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsXml(byte[] data)
        {
            string text = GetBeginning(data);
            return text.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsHtml(byte[] data)
        {
            string text = GetBeginning(data);

            return text.StartsWith("<!DOCTYPE html", StringComparison.OrdinalIgnoreCase) ||
                   text.StartsWith("<html", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsJson(byte[] data)
        {
            string text = GetBeginning(data);

            if (text.Length == 0)
                return false;

            if (text[0] != '{' && text[0] != '[')
                return false;

            return IsUtf8Text(data);
        }

        private static string GetBeginning(byte[] data)
        {
            int length = Math.Min(data.Length, 4096);
            string text = Encoding.UTF8.GetString(data, 0, length);

            return text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        }

        private static bool IsUtf8Text(byte[] data)
        {
            try
            {
                new UTF8Encoding(false, true).GetString(data);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsUtf16Text(byte[] data)
        {
            if (data.Length < 2)
                return false;

            bool littleEndian = data[0] == 0xFF && data[1] == 0xFE;
            bool bigEndian = data[0] == 0xFE && data[1] == 0xFF;

            if (!littleEndian && !bigEndian)
                return false;

            try
            {
                Encoding encoding = littleEndian ? Encoding.Unicode : Encoding.BigEndianUnicode;
                encoding.GetString(data, 2, data.Length - 2);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}