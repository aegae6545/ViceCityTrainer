// Ultra.cs - 奥特曼模型（侠盗无双 0.3 的 player.dff）可逆安装。
// 做法：往 models\gta3.img 末尾追加新的 player.dff，改 gta3.dir 对应条目的
// offset/size（单位均为 2048 字节扇区）；备份原条目 + 原 player.bmp，可一键还原。
// 原 player.dff 数据不覆盖（只改目录指针），还原只需写回旧 offset/size。
using System;
using System.IO;
using System.Text;

namespace VCMod
{
    internal static class Ultra
    {
        public const string DffName = "player.dff";
        private const int Sector = 2048;

        public static string FindGameDir()
        {
            string d = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 5 && !string.IsNullOrEmpty(d); i++)
            {
                if (File.Exists(Path.Combine(d, "models\\gta3.img"))) return d.TrimEnd('\\');
                DirectoryInfo p = Directory.GetParent(d.TrimEnd('\\'));
                if (p == null) break;
                d = p.FullName;
            }
            return null;
        }

        private static string BackupDir(string game)
        {
            string b = Path.Combine(game, "工具\\备份");
            Directory.CreateDirectory(b);
            return b;
        }

        private static string BackupFile(string game) { return Path.Combine(BackupDir(game), "ultraman.txt"); }

        /// <summary>找 gta3.dir 里以 name 开头的条目（名字后面常有内存垃圾字节）。</summary>
        public static int FindEntry(byte[] dir, string name)
        {
            for (int i = 0; i + 32 <= dir.Length; i += 32)
            {
                string n = Encoding.ASCII.GetString(dir, i + 8, 24).TrimEnd('\0', ' ');
                if (n.StartsWith(name, StringComparison.OrdinalIgnoreCase)) return i / 32;
            }
            return -1;
        }

        public static string Status()
        {
            string game = FindGameDir();
            if (game == null) return "找不到游戏目录（models\\gta3.img）";
            string dirPath = Path.Combine(game, "models\\gta3.dir");
            if (!File.Exists(dirPath)) return "找不到 gta3.dir";
            byte[] dir = File.ReadAllBytes(dirPath);
            int idx = FindEntry(dir, DffName);
            if (idx < 0) return "gta3.dir 里没有 player.dff";
            uint off = BitConverter.ToUInt32(dir, idx * 32);
            uint size = BitConverter.ToUInt32(dir, idx * 32 + 4);
            bool installed = File.Exists(BackupFile(game));
            return string.Format("game={0}\nentry={1} off={2} size={3} (bytes={4})\n备份={5} {6}",
                game, idx, off, size, (long)off * Sector, installed ? "有" : "无",
                installed ? File.ReadAllText(BackupFile(game)).Replace("\r", "").Replace("\n", " | ") : "");
        }

        /// <summary>安装：追加 dff + 改目录条目；备份原条目与 player.bmp。需要游戏已退出。</summary>
        public static string Install(string dffPath, string bmpPath)
        {
            string game = FindGameDir();
            if (game == null) return "找不到游戏目录";
            string dirPath = Path.Combine(game, "models\\gta3.dir");
            string imgPath = Path.Combine(game, "models\\gta3.img");
            if (!File.Exists(dffPath)) return "找不到 dff：" + dffPath;

            byte[] dir = File.ReadAllBytes(dirPath);
            int idx = FindEntry(dir, DffName);
            if (idx < 0) return "gta3.dir 里没有 player.dff";
            uint oldOff = BitConverter.ToUInt32(dir, idx * 32);
            uint oldSize = BitConverter.ToUInt32(dir, idx * 32 + 4);

            byte[] dff = File.ReadAllBytes(dffPath);
            if (dff.Length < 16 || BitConverter.ToUInt32(dff, 0) != 0x10) return "dff 头不是 RenderWare clump";

            long imgLen;
            FileStream img;
            bool imgRo = (File.GetAttributes(imgPath) & FileAttributes.ReadOnly) != 0;
            try
            {
                if (imgRo) File.SetAttributes(imgPath, File.GetAttributes(imgPath) & ~FileAttributes.ReadOnly);
                img = new FileStream(imgPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            }
            catch (Exception ex) { return "gta3.img 打不开（先退出游戏）：" + ex.Message; }

            long newOffBytes;
            using (img)
            {
                imgLen = img.Length;
                newOffBytes = ((imgLen + Sector - 1) / Sector) * (long)Sector;
                img.Seek(newOffBytes, SeekOrigin.Begin);
                img.Write(dff, 0, dff.Length);
                long pad = ((dff.Length + Sector - 1) / Sector) * (long)Sector - dff.Length;
                if (pad > 0) img.Write(new byte[pad], 0, (int)pad);
                img.Flush();
            }
            if (imgRo) File.SetAttributes(imgPath, File.GetAttributes(imgPath) | FileAttributes.ReadOnly);

            uint newOff = (uint)(newOffBytes / Sector);
            uint newSize = (uint)(((dff.Length + Sector - 1) / Sector));

            // 备份（保留最初的 oldOff/oldSize，更新 newOff/newSize）
            string bak = BackupFile(game);
            uint bOldOff = oldOff, bOldSize = oldSize; int bRo = imgRo ? 1 : 0;
            if (File.Exists(bak))
            {
                foreach (string line in File.ReadAllLines(bak))
                {
                    string[] kv = line.Split('=');
                    if (kv.Length != 2) continue;
                    if (kv[0] == "oldOff") bOldOff = uint.Parse(kv[1]);
                    else if (kv[0] == "oldSize") bOldSize = uint.Parse(kv[1]);
                    else if (kv[0] == "ro") bRo = int.Parse(kv[1]);
                }
            }
            else
            {
                string dirBak = dirPath + ".bak_ultra";
                if (!File.Exists(dirBak)) File.Copy(dirPath, dirBak, true);
            }
            File.WriteAllText(bak, string.Format(
                "game={0}\nindex={1}\noldOff={2}\noldSize={3}\noldImgLen={4}\nnewOff={5}\nnewSize={6}\nro={7}\n",
                game, idx, bOldOff, bOldSize, imgLen, newOff, newSize, bRo));

            // 改目录（gta3.dir 可能也是只读）
            bool dirRo = (File.GetAttributes(dirPath) & FileAttributes.ReadOnly) != 0;
            if (dirRo) File.SetAttributes(dirPath, File.GetAttributes(dirPath) & ~FileAttributes.ReadOnly);
            byte[] newoff = BitConverter.GetBytes(newOff), newsize = BitConverter.GetBytes(newSize);
            Array.Copy(newoff, 0, dir, idx * 32, 4);
            Array.Copy(newsize, 0, dir, idx * 32 + 4, 4);
            File.WriteAllBytes(dirPath, dir);
            if (dirRo) File.SetAttributes(dirPath, File.GetAttributes(dirPath) | FileAttributes.ReadOnly);

            string bmpMsg = "";
            if (!string.IsNullOrEmpty(bmpPath) && File.Exists(bmpPath))
            {
                try
                {
                    string dst = Path.Combine(game, "models\\generic\\player.bmp");
                    bool bro = File.Exists(dst) && (File.GetAttributes(dst) & FileAttributes.ReadOnly) != 0;
                    if (bro) File.SetAttributes(dst, File.GetAttributes(dst) & ~FileAttributes.ReadOnly);
                    if (File.Exists(dst) && !File.Exists(dst + ".bak_ultra")) File.Copy(dst, dst + ".bak_ultra", true);
                    File.Copy(bmpPath, dst, true);
                    bmpMsg = " player.bmp 已替换";
                }
                catch (Exception ex) { bmpMsg = " player.bmp 跳过了（" + ex.Message + "）"; }
            }

            return string.Format("已安装：entry={0} 新 off={1} size={2}（{3} 字节）{4}；重启游戏生效",
                idx, newOff, newSize, dff.Length, bmpMsg);
        }

        /// <summary>还原：写回备份里的旧 offset/size，恢复 player.bmp。</summary>
        public static string Uninstall()
        {
            string game = FindGameDir();
            if (game == null) return "找不到游戏目录";
            string bak = BackupFile(game);
            if (!File.Exists(bak)) return "没有备份，可能没装过";
            string dirPath = Path.Combine(game, "models\\gta3.dir");
            int idx = 0; uint oldOff = 0, oldSize = 0; int ro = 0;
            foreach (string line in File.ReadAllLines(bak))
            {
                string[] kv = line.Split('=');
                if (kv.Length != 2) continue;
                if (kv[0] == "index") idx = int.Parse(kv[1]);
                else if (kv[0] == "oldOff") oldOff = uint.Parse(kv[1]);
                else if (kv[0] == "oldSize") oldSize = uint.Parse(kv[1]);
                else if (kv[0] == "ro") ro = int.Parse(kv[1]);
            }
            string imgPath = Path.Combine(game, "models\\gta3.img");
            try { if (File.Exists(imgPath)) File.SetAttributes(imgPath, File.GetAttributes(imgPath) & ~FileAttributes.ReadOnly); } catch { }
            byte[] dir = File.ReadAllBytes(dirPath);
            if ((idx + 1) * 32 > dir.Length) return "gta3.dir 尺寸不对";
            bool dirRo = (File.GetAttributes(dirPath) & FileAttributes.ReadOnly) != 0;
            if (dirRo) File.SetAttributes(dirPath, File.GetAttributes(dirPath) & ~FileAttributes.ReadOnly);
            Array.Copy(BitConverter.GetBytes(oldOff), 0, dir, idx * 32, 4);
            Array.Copy(BitConverter.GetBytes(oldSize), 0, dir, idx * 32 + 4, 4);
            File.WriteAllBytes(dirPath, dir);
            if (dirRo) File.SetAttributes(dirPath, File.GetAttributes(dirPath) | FileAttributes.ReadOnly);

            string dst = Path.Combine(game, "models\\generic\\player.bmp");
            string bmpBak = dst + ".bak_ultra";
            if (File.Exists(bmpBak)) { File.Copy(bmpBak, dst, true); File.Delete(bmpBak); }
            File.Delete(bak);
            try { if (ro != 0 && File.Exists(imgPath)) File.SetAttributes(imgPath, File.GetAttributes(imgPath) | FileAttributes.ReadOnly); } catch { }
            return string.Format("已还原：entry={0} off={1} size={2}；重启游戏生效", idx, oldOff, oldSize);
        }
    }
}