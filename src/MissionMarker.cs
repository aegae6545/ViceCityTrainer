// MissionMarker.cs - 任务地图标记：用游戏自己的 SCM 指令在雷达上打点，60 秒后自动移除。
// 社区资料：02A7 = create_icon_marker_and_sphere，雷达上任意距离可见；0164 = disable_marker，按句柄移除。
// 只发游戏脚本指令，不写存档，不改 main.scm。
using System;

namespace VCMod
{
    internal static class MissionMarker
    {
        public const int OP_ADD_CONTACT_BLIP = 0x02A7;   // x, y, z, sprite, -> handle
        public const int OP_REMOVE_BLIP = 0x0164;        // disable_marker(handle)
        public const int SPRITE_MAP_HERE = 2;            // eRadarSprite: MAP_HERE（黄色地图标记）
        public const int LifeSeconds = 60;

        private static readonly object _lock = new object();
        private static int _handle = -1;                 // -1 = 没有标记；0 也可能是合法句柄
        private static float _x, _y;
        private static DateTime _expireUtc;
        private static DateTime _nextTryUtc;
        private static int _removeTries;
        private static string _name = "";

        /// <summary>由主界面赋值，用来把自动消失写进日志。</summary>
        public static Action<string> Log;

        public static bool HasLiveMarker
        {
            get { lock (_lock) { return _handle >= 0; } }
        }

        /// <summary>给选中的任务打一个雷达标记；已有标记会先移除。</summary>
        public static string Mark(MissionDef m)
        {
            if (m == null) return "先在列表里选一个任务";
            if (!G.Ready) return "未连接游戏";
            if (!Scm.Ready) return "游戏脚本指令桥不可用：" + (Scm.LastError ?? "未知原因");

            MissionExtra info = MissionInfo.Get(m);
            if (info == null || !info.HasPoint)
                return "「" + m.Name + "」没有固定接取点，不需要地图标记";

            float x, y, z;
            info.PickNearest(out x, out y, out z);

            int old;
            float ox, oy;
            string oldName;
            lock (_lock)
            {
                old = _handle;
                ox = _x; oy = _y;
                oldName = _name;
                _handle = -1;
                _name = "";
            }
            if (old >= 0)
            {
                // 这里不能用短超时的 RunWait：点按钮时游戏常被切到后台/暂停，200ms 内删不掉旧标记，
                // 结果新旧两个点同时留在雷达上。Run 会先唤醒游戏再走主线程钩子，失败就把旧句柄留着。
                Scm.Run(OP_REMOVE_BLIP, old);
                if (Scm.LastError.Length > 0)
                {
                    lock (_lock)
                    {
                        _handle = old; _x = ox; _y = oy; _name = oldName;
                    }
                    return "旧标记移除失败：" + Scm.LastError + "（切回游戏后再点一次）";
                }
            }

            int h = Scm.Run(OP_ADD_CONTACT_BLIP, x, y, z, SPRITE_MAP_HERE, new OutLocal(0));
            if (Scm.LastError.Length > 0)
                return "标记失败：" + Scm.LastError;
            if (h < 0) return "标记失败：游戏没有返回雷达点句柄";

            lock (_lock)
            {
                _handle = h;
                _x = x; _y = y;
                _expireUtc = DateTime.UtcNow.AddSeconds(LifeSeconds);
                _nextTryUtc = DateTime.UtcNow;
                _removeTries = 0;
                _name = m.Name;
            }
            return "已在地图标记「" + m.Name + "」（" + x.ToString("F0") + ", " + y.ToString("F0") +
                   "），" + LifeSeconds + " 秒后自动消失";
        }

        /// <summary>后台 20ms 调用：到点后用 0164 移除；游戏暂停/加载时下一轮再试。</summary>
        public static void Tick()
        {
            int h;
            float x, y;
            string name;
            lock (_lock)
            {
                h = _handle;
                if (h < 0 || DateTime.UtcNow < _expireUtc || DateTime.UtcNow < _nextTryUtc) return;
                _nextTryUtc = DateTime.UtcNow.AddMilliseconds(500);
                x = _x; y = _y;
                name = _name;
            }
            if (!G.Ready) { Reset(); return; }
            if (!Scm.Ready) return;

            Scm.RunWait(120, OP_REMOVE_BLIP, h);
            if (Scm.LastError.Length > 0) return;    // 暂停/菜单时脚本线程忙，保留句柄下轮重试

            if (StillExists(x, y))
            {
                // 句柄正确时 0164 会立刻生效；连续几次还在，说明游戏没接受这个句柄。
                bool giveUp;
                lock (_lock)
                {
                    if (_handle != h) return;
                    giveUp = ++_removeTries >= 6;
                }
                if (giveUp)
                {
                    lock (_lock) { _handle = -1; _name = ""; }
                    if (Log != null) Log("地图标记移除失败（句柄 " + h + "），游戏可能忽略了这条指令");
                }
                return;
            }

            lock (_lock)
            {
                if (_handle == h) { _handle = -1; _name = ""; }
            }
            if (Log != null) Log("地图标记已自动消失：" + name);
        }

        /// <summary>连接/断开/退出时清掉句柄；游戏重启后旧句柄已无意义。</summary>
        public static void Reset()
        {
            lock (_lock)
            {
                _handle = -1;
                _name = "";
            }
        }

        /// <summary>立即移除当前标记（退出修改器、重新连接时用）。</summary>
        public static void RemoveNow()
        {
            int h;
            lock (_lock)
            {
                h = _handle;
                _handle = -1;
                _name = "";
            }
            if (h >= 0 && Scm.Ready && G.Ready) Scm.RunWait(200, OP_REMOVE_BLIP, h);
        }

        private static bool StillExists(float x, float y)
        {
            try
            {
                foreach (G.Blip b in G.GetBlips())
                {
                    if (b.Sprite != SPRITE_MAP_HERE) continue;
                    float dx = b.X - x, dy = b.Y - y;
                    if (dx * dx + dy * dy <= 25f) return true;
                }
            }
            catch { }
            return false;
        }
    }
}
