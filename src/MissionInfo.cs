// MissionInfo.cs - 任务说明数据（地点 / 触发条件 / 前置 / 地图标记坐标）
// 由 main.scm 反汇编提取：offer 脚本的 near_point / in_cube 检查坐标，MAIN 里的坐标全局与购买点。
using System;
using System.Collections.Generic;

namespace VCMod
{
    internal sealed class MissionExtra
    {
        public readonly string Location;
        public readonly string Trigger;
        public readonly string Prereq;
        public readonly float[] Points;   // x,y,z 三元组；可多个（披萨店）

        public MissionExtra(string location, string trigger, string prereq, float[] points)
        {
            Location = location; Trigger = trigger; Prereq = prereq; Points = points;
        }

        public bool HasPoint { get { return Points != null && Points.Length >= 3; } }

        /// <summary>多点时取离玩家最近的一处；读不到玩家坐标时取第一处。</summary>
        public void PickNearest(out float x, out float y, out float z)
        {
            x = Points[0]; y = Points[1]; z = Points[2];
            if (Points.Length <= 3 || !G.Ready) return;
            float px, py, pz;
            if (!G.GetPos(out px, out py, out pz)) return;
            float best = float.MaxValue;
            for (int i = 0; i + 2 < Points.Length; i += 3)
            {
                float dx = Points[i] - px, dy = Points[i + 1] - py, dz = Points[i + 2] - pz;
                float d = dx * dx + dy * dy + dz * dz;
                if (d < best) { best = d; x = Points[i]; y = Points[i + 1]; z = Points[i + 2]; }
            }
        }
    }

    internal static class MissionInfo
    {
        private static readonly Dictionary<string, MissionExtra> Map = new Dictionary<string, MissionExtra>(StringComparer.OrdinalIgnoreCase)
        {
            { "HOT", new MissionExtra("Ocean View 酒店门口（Ocean Beach 海洋海滩，游戏起始安全屋）", "开场剧情结束、可以自由行动后，走到酒店门口的粉色任务光圈", "游戏开始", new float[] { 209.5f, -1288.9f, 12.4f }) },
            { "LAW1", new MissionExtra("肯·罗森伯格律师事务所门口（Washington Beach 华盛顿海滩）", "走到事务所门口的粉色任务光圈", "完成《老朋友》", new float[] { 119.2f, -826.9f, 9.7f }) },
            { "LAW2", new MissionExtra("肯·罗森伯格律师事务所门口（Washington Beach 华盛顿海滩）", "走到事务所门口的粉色任务光圈", "完成《派对》", new float[] { 119.2f, -826.9f, 9.7f }) },
            { "LAW3", new MissionExtra("肯·罗森伯格律师事务所门口（Washington Beach 华盛顿海滩）", "走到事务所门口的粉色任务光圈", "完成《后巷斗殴》", new float[] { 119.2f, -826.9f, 9.7f }) },
            { "LAW4", new MissionExtra("肯·罗森伯格律师事务所门口（Washington Beach 华盛顿海滩）", "走到事务所门口的粉色任务光圈", "完成《陪审团之怒》", new float[] { 119.2f, -826.9f, 9.7f }) },
            { "GEN1", new MissionExtra("科尔特斯上校的游艇甲板（Ocean Bay 游艇码头，华盛顿海滩以南）", "走到游艇甲板上的粉色任务光圈", "完成《暴动》", new float[] { -246.6f, -1360.5f, 7.3f }) },
            { "GEN2", new MissionExtra("科尔特斯上校的游艇甲板（Ocean Bay 游艇码头，华盛顿海滩以南）", "走到游艇甲板上的粉色任务光圈", "完成《叛徒》", new float[] { -246.6f, -1360.5f, 7.3f }) },
            { "GEN3", new MissionExtra("科尔特斯上校的游艇甲板（Ocean Bay 游艇码头，华盛顿海滩以南）", "走到游艇甲板上的粉色任务光圈", "完成《商场枪战》", new float[] { -246.6f, -1360.5f, 7.3f }) },
            { "GEN4", new MissionExtra("科尔特斯上校的游艇甲板（Ocean Bay 游艇码头，华盛顿海滩以南）", "走到游艇甲板上的粉色任务光圈", "完成《金边86》", new float[] { -246.6f, -1360.5f, 7.3f }) },
            { "GEN5", new MissionExtra("科尔特斯上校的游艇甲板（Ocean Bay 游艇码头，华盛顿海滩以南）", "走到游艇甲板上的粉色任务光圈", "完成《是的，长官！》和《死囚》", new float[] { -246.6f, -1360.5f, 7.3f }) },
            { "BAR1", new MissionExtra("迪亚兹豪宅前院（Starfish Island 星鱼岛）", "走到豪宅前院的粉色任务光圈", "完成《守护天使》", new float[] { -378.5f, -551.3f, 18.2f }) },
            { "BAR2", new MissionExtra("迪亚兹豪宅前院（Starfish Island 星鱼岛）", "走到豪宅前院的粉色任务光圈", "完成《追逐》", new float[] { -378.5f, -551.3f, 18.2f }) },
            { "BAR3", new MissionExtra("迪亚兹豪宅前院（Starfish Island 星鱼岛）", "走到豪宅前院的粉色任务光圈", "完成《金边86》", new float[] { -378.5f, -551.3f, 18.2f }) },
            { "BAR4", new MissionExtra("迪亚兹豪宅前院（Starfish Island 星鱼岛）", "走到豪宅前院的粉色任务光圈", "完成《最快的船》", new float[] { -378.5f, -551.3f, 18.2f }) },
            { "BAR5", new MissionExtra("迪亚兹豪宅前院（Starfish Island 星鱼岛）", "走到豪宅前院的粉色任务光圈", "完成《死囚》", new float[] { -378.5f, -551.3f, 18.2f }) },
            { "KEN1", new MissionExtra("马里布俱乐部入口（Vice Point 罪恶角东侧）", "走进俱乐部入口的粉色任务光圈", "完成《供需》和《是的，长官！》", new float[] { 491.0f, -77.7f, 10.4f }) },
            { "SER1", new MissionExtra("Leaf Links 高尔夫球场会所（Avery Carrington 的地盘）", "走到高尔夫会所前的粉色任务光圈", "完成《暴动》", new float[] { 257.1f, -231.7f, 10.0f }) },
            { "SER2", new MissionExtra("Leaf Links 高尔夫球场会所（Avery Carrington 的地盘）", "走到高尔夫会所前的粉色任务光圈", "完成《四号铁杆》", new float[] { 257.1f, -231.7f, 10.0f }) },
            { "SER3", new MissionExtra("Leaf Links 高尔夫球场会所（Avery Carrington 的地盘）", "走到高尔夫会所前的粉色任务光圈", "完成《破坏者》", new float[] { 257.1f, -231.7f, 10.0f }) },
            { "BANK1", new MissionExtra("马里布俱乐部内部任务点（Vice Point 罪恶角东侧）", "购买马里布俱乐部后，走进俱乐部内的任务点", "购买马里布俱乐部后", new float[] { 463.9f, -58.5f, 10.5f }) },
            { "BANK2", new MissionExtra("马里布俱乐部内部任务点（Vice Point 罪恶角东侧）", "购买马里布俱乐部后，走进俱乐部内的任务点", "完成《无路可逃？》", new float[] { 463.9f, -58.5f, 10.5f }) },
            { "BANK3", new MissionExtra("马里布俱乐部内部任务点（Vice Point 罪恶角东侧）", "购买马里布俱乐部后，走进俱乐部内的任务点", "完成《神枪手》", new float[] { 463.9f, -58.5f, 10.5f }) },
            { "BANK4", new MissionExtra("马里布俱乐部内部任务点（Vice Point 罪恶角东侧）", "购买马里布俱乐部后，走进俱乐部内的任务点", "完成《车手》", new float[] { 463.9f, -58.5f, 10.5f }) },
            { "PHI1", new MissionExtra("Phil's Army Surplus 军需店门口（Little Haiti 小海地）", "走到店门口的粉色任务光圈", "完成《大买卖》", new float[] { -1101.1f, 343.2f, 10.2f }) },
            { "PHI2", new MissionExtra("Phil's Army Surplus 军需店门口（Little Haiti 小海地）", "走到店门口的粉色任务光圈", "完成《军火贩子》", new float[] { -1101.1f, 343.2f, 10.2f }) },
            { "PORN1", new MissionExtra("电影厂厂区任务点（Prawn Island 虾岛）", "购买电影厂后，走到厂区内的任务点", "购买电影厂后", new float[] { -69.4f, 932.7f, 9.9f }) },
            { "PORN2", new MissionExtra("电影厂厂区任务点（Prawn Island 虾岛）", "购买电影厂后，走到厂区内的任务点", "完成《招募新兵》", new float[] { -69.4f, 932.7f, 9.9f }) },
            { "PORN3", new MissionExtra("电影厂厂区任务点（Prawn Island 虾岛）", "购买电影厂后，走到厂区内的任务点", "完成《笨蛋迪多》", new float[] { -69.4f, 932.7f, 9.9f }) },
            { "PORN4", new MissionExtra("电影厂厂区任务点（Prawn Island 虾岛）", "购买电影厂后，走到厂区内的任务点", "完成《玛莎的艳照》", new float[] { -69.4f, 932.7f, 9.9f }) },
            { "PRO1", new MissionExtra("迪亚兹豪宅内部任务点（Starfish Island 星鱼岛）", "完成《除掉他》后，走到豪宅内的任务点", "完成《除掉他》", new float[] { -378.3f, -579.8f, 24.5f }) },
            { "PRO2", new MissionExtra("迪亚兹豪宅内部任务点（Starfish Island 星鱼岛）", "完成《除掉他》后，走到豪宅内的任务点", "完成《敲诈》", new float[] { -397.4f, -561.3f, 18.7f }) },
            { "PRO3", new MissionExtra("迪亚兹豪宅内部任务点（Starfish Island 星鱼岛）", "完成《除掉他》后，走到豪宅内的任务点", "完成《酒吧斗殴》", new float[] { -348.5f, -541.8f, 16.4f }) },
            { "COU1", new MissionExtra("印制厂厂区任务点（Little Havana 小哈瓦那西侧）", "购买印制厂后，走到厂内的任务点", "购买印制厂后", new float[] { -1062.6f, -278.8f, 11.0f }) },
            { "COU2", new MissionExtra("印制厂厂区任务点（Little Havana 小哈瓦那西侧）", "购买印制厂后，走到厂内的任务点", "完成《和盘托出》", new float[] { -1062.6f, -278.8f, 11.0f }) },
            { "COUBUY", new MissionExtra("印制厂门口（Little Havana 小哈瓦那西侧）", "资金足够时走到门口的粉色购买点，按提示键购买", "无（资金足够即可）", new float[] { -1059.6f, -274.5f, 11.4f }) },
            { "CARBUY", new MissionExtra("阳光车行门口（Little Havana 南部）", "资金足够时走到门口的粉色购买点，按提示键购买", "无（资金足够即可）", new float[] { -1007.3f, -869.9f, 12.8f }) },
            { "PORNBUY", new MissionExtra("电影厂门口（Prawn Island 虾岛）", "资金足够时走到门口的粉色购买点，按提示键购买", "无（资金足够即可）", new float[] { 15.2f, 962.6f, 10.9f }) },
            { "ICEBUY", new MissionExtra("樱桃冰激凌厂门口（Little Havana 南部）", "资金足够时走到门口的粉色购买点，按提示键购买", "无（资金足够即可）", new float[] { -864.3f, -576.6f, 11.0f }) },
            { "TAXIBUY", new MissionExtra("考夫曼出租车公司门口（Little Haiti 南侧）", "资金足够时走到门口的粉色购买点，按提示键购买", "无（资金足够即可）", new float[] { -1011.7f, 203.9f, 11.2f }) },
            { "BANKBUY", new MissionExtra("马里布俱乐部门口（Vice Point 罪恶角东侧）", "资金足够时走到门口的粉色购买点，按提示键购买", "无（资金足够即可）", new float[] { 487.2f, -81.5f, 11.4f }) },
            { "BOATBUY", new MissionExtra("船厂门口（Viceport 维斯特港）", "资金足够时走到门口的粉色购买点，按提示键购买", "无（资金足够即可）", new float[] { -685.8f, -1495.6f, 12.5f }) },
            { "STRPBUY", new MissionExtra("极点俱乐部门口（Ocean Beach 海洋海滩南侧）", "资金足够时走到门口的粉色购买点，按提示键购买", "无（资金足够即可）", new float[] { 99.5f, -1468.5f, 9.9f }) },
            { "NBMNBUY", new MissionExtra("El Swanko Casa 安全屋门口（Vice Point 罪恶角西侧）", "资金足够时走到门口的粉色购买点，按提示键购买；买下后成为可存档安全屋", "价格 $8,000", new float[] { 428.4f, 605.9f, 12.2f }) },
            { "LNKVBY", new MissionExtra("Links View 公寓门口（Vice Point 罪恶角）", "资金足够时走到门口的粉色购买点，按提示键购买；买下后成为可存档安全屋", "价格 $6,000", new float[] { 304.5f, 376.3f, 12.7f }) },
            { "HYCOBY", new MissionExtra("Hyman Condo 公寓门口（Downtown 市中心，体育场旁）", "资金足够时走到门口的粉色购买点，按提示键购买；买下后成为可存档安全屋", "价格 $14,000", new float[] { -834.8f, 1306.9f, 11.0f }) },
            { "OCHEBY", new MissionExtra("Ocean Heights 公寓门口（Ocean Beach 海洋海滩南侧）", "资金足够时走到门口的粉色购买点，按提示键购买；买下后成为可存档安全屋", "价格 $7,000", new float[] { 14.0f, -1500.7f, 12.7f }) },
            { "WASHBY", new MissionExtra("1102 Washington Street 公寓门口（Washington Beach 华盛顿海滩）", "资金足够时走到门口的粉色购买点，按提示键购买；买下后成为可存档安全屋", "价格 $3,000", new float[] { 88.5f, -804.7f, 11.2f }) },
            { "VCPTBY", new MissionExtra("3321 Vice Point 公寓门口（Vice Point 罪恶角北部，商场附近）", "资金足够时走到门口的粉色购买点，按提示键购买；买下后成为可存档安全屋", "价格 $2,500", new float[] { 531.4f, 1273.7f, 17.6f }) },
            { "SKUMBY", new MissionExtra("Skumole Shack 安全屋门口（Downtown 市中心西侧）", "资金足够时走到门口的粉色购买点，按提示键购买；买下后成为可存档安全屋", "价格 $1,000", new float[] { -560.1f, 703.6f, 20.5f }) },
            { "FIN1", new MissionExtra("印制厂厂区任务点（Little Havana 小哈瓦那西侧）", "完成《拦截信使》后，走到厂内的任务点", "完成《拦截信使》和《警察地盘》", new float[] { -1062.6f, -278.8f, 11.0f }) },
            { "FIN2", new MissionExtra("Vercetti 庄园内部（Starfish Island 星鱼岛，原迪亚兹豪宅）", "完成《收拾收藏家》后，走到庄园内触发最终任务", "完成《收拾收藏家》", new float[] { -378.3f, -579.8f, 24.5f }) },
            { "BIK1", new MissionExtra("Big Mitch Baker 的酒吧门口（Downtown 市中心西侧，桥边）", "走到酒吧门口的粉色任务光圈", "完成《爱情果汁》", new float[] { -597.3f, 652.9f, 10.0f }) },
            { "BIK2", new MissionExtra("Big Mitch Baker 的酒吧门口（Downtown 市中心西侧，桥边）", "走到酒吧门口的粉色任务光圈", "完成《合金车轮》", new float[] { -597.3f, 652.9f, 10.0f }) },
            { "BIK3", new MissionExtra("Big Mitch Baker 的酒吧门口（Downtown 市中心西侧，桥边）", "走到酒吧门口的粉色任务光圈", "完成《合金车轮》和《惹是生非》", new float[] { -597.3f, 652.9f, 10.0f }) },
            { "CUB1", new MissionExtra("古巴帮咖啡馆门口（Little Havana 小哈瓦那）", "走到咖啡馆门口的粉色任务光圈", "完成《廉价暗杀》", new float[] { -1170.0f, -606.9f, 10.6f }) },
            { "CUB2", new MissionExtra("古巴帮咖啡馆门口（Little Havana 小哈瓦那）", "走到咖啡馆门口的粉色任务光圈", "完成《特技船挑战》", new float[] { -1170.0f, -606.9f, 10.6f }) },
            { "CUB3", new MissionExtra("古巴帮咖啡馆门口（Little Havana 小哈瓦那）", "走到咖啡馆门口的粉色任务光圈", "完成《炮灰》", new float[] { -1170.0f, -606.9f, 10.6f }) },
            { "CUB4", new MissionExtra("古巴帮咖啡馆门口（Little Havana 小哈瓦那）", "走到咖啡馆门口的粉色任务光圈", "完成《海上交火》", new float[] { -1170.0f, -606.9f, 10.6f }) },
            { "HAT1", new MissionExtra("海地人据点院子（Little Haiti 小海地，Auntie Poulet 处）", "走到据点门口的粉色任务光圈", "完成《特技船挑战》", new float[] { -962.4f, 143.0f, 8.2f }) },
            { "HAT2", new MissionExtra("海地人据点院子（Little Haiti 小海地，Auntie Poulet 处）", "走到据点门口的粉色任务光圈", "完成《伏都惊魂》", new float[] { -962.4f, 143.0f, 8.2f }) },
            { "HAT3", new MissionExtra("海地人据点院子（Little Haiti 小海地，Auntie Poulet 处）", "走到据点门口的粉色任务光圈", "完成《轰炸》", new float[] { -962.4f, 143.0f, 8.2f }) },
            { "ROC1", new MissionExtra("Love Fist 录音室门口（Downtown 市中心，音乐厅旁）", "走到录音室门口的粉色任务光圈", "完成《除掉他》", new float[] { -875.5f, 1159.3f, 10.2f }) },
            { "ROC2", new MissionExtra("Love Fist 录音室门口（Downtown 市中心，音乐厅旁）", "走到录音室门口的粉色任务光圈", "完成《爱情果汁》", new float[] { -875.5f, 1159.3f, 10.2f }) },
            { "ROC3", new MissionExtra("Love Fist 录音室门口（Downtown 市中心，音乐厅旁）", "走到录音室门口的粉色任务光圈", "完成《精神病杀手》", new float[] { -875.5f, 1159.3f, 10.2f }) },
            { "SHOOT", new MissionExtra("Ammu-Nation 射击场（Downtown 市中心）", "完成《神枪手》后，走进射击场，按提示开始射击训练", "完成《神枪手》", new float[] { -665.6f, 1231.9f, 10.1f }) },
            { "ASSIN_1", new MissionExtra("小哈瓦那电话亭（银行大楼附近的路边）", "电话亭响起时走到旁边，按提示键接听", "完成《陪审团之怒》", new float[] { -853.0f, -302.0f, 10.0f }) },
            { "ASSIN_2", new MissionExtra("小哈瓦那电话亭（银行大楼附近的路边）", "电话亭响起时走到旁边，按提示键接听", "完成《路杀》", new float[] { -853.0f, -302.0f, 10.0f }) },
            { "ASSIN_3", new MissionExtra("小哈瓦那电话亭（银行大楼附近的路边）", "电话亭响起时走到旁边，按提示键接听", "完成《做掉妻子》", new float[] { -853.0f, -302.0f, 10.0f }) },
            { "ASSIN_4", new MissionExtra("小哈瓦那电话亭（银行大楼附近的路边）", "电话亭响起时走到旁边，按提示键接听", "完成《汽车自杀》", new float[] { -853.0f, -302.0f, 10.0f }) },
            { "ASSIN_5", new MissionExtra("小哈瓦那电话亭（银行大楼附近的路边）", "电话亭响起时走到旁边，按提示键接听", "完成《登记入住》", new float[] { -853.0f, -302.0f, 10.0f }) },
            { "TWAR1", new MissionExtra("考夫曼出租车公司院内任务点（Little Haiti 南侧）", "购买考夫曼出租车公司后，走到公司内的任务点", "购买考夫曼出租车公司后", new float[] { -1003.1f, 207.0f, 10.0f }) },
            { "TWAR2", new MissionExtra("考夫曼出租车公司院内任务点（Little Haiti 南侧）", "购买考夫曼出租车公司后，走到公司内的任务点", "完成《贵宾》", new float[] { -1003.1f, 207.0f, 10.0f }) },
            { "TWAR3", new MissionExtra("考夫曼出租车公司院内任务点（Little Haiti 南侧）", "购买考夫曼出租车公司后，走到公司内的任务点", "完成《友好竞争》", new float[] { -1003.1f, 207.0f, 10.0f }) },
            { "TAXI_L", new MissionExtra("全城任意地点（无固定接取点）", "坐进任意出租车，按任务提示开始载客", "无", null) },
            { "AMBULA", new MissionExtra("全城任意地点（无固定接取点）", "坐进任意救护车，按任务提示开始救人", "无", null) },
            { "FIRE", new MissionExtra("全城任意地点（无固定接取点）", "坐进任意消防车，按任务提示开始灭火", "无", null) },
            { "COP", new MissionExtra("全城任意地点（无固定接取点）", "坐进任意警车，按任务提示开始巡逻", "无", null) },
            { "STADIUM", new MissionExtra("Hyman Memorial Stadium 体育场入口（Downtown 西北）", "游戏时间 20:00–24:00 进入体育场入口光圈，选择赛事", "无", new float[] { -1110.3f, 1331.1f, 20.1f }) },
            { "RACES", new MissionExtra("阳光车行内（Little Havana 南部）", "购买阳光车行后，在车行内选择赛车", "购买阳光车行", new float[] { -967.7f, -827.3f, 5.8f }) },
            { "ICE1", new MissionExtra("樱桃冰激凌厂区（Little Havana 南部）", "购买冰激凌厂后，驾驶冰激凌车进入厂区光圈", "购买樱桃冰激凌厂", new float[] { -865.9f, -571.9f, 11.0f }) },
            { "HELI1", new MissionExtra("市中心直升机停机坪（Downtown 西北侧）", "驾驶直升机进入停机坪光圈", "无", new float[] { -569.1f, 851.1f, 22.8f }) },
            { "HELI2", new MissionExtra("海洋海滩直升机停机坪（Ocean Beach 南侧）", "驾驶直升机进入停机坪光圈", "无", new float[] { 28.4f, -1311.8f, 16.5f }) },
            { "HELI3", new MissionExtra("罪恶角直升机停机坪（Vice Point 北部）", "驾驶直升机进入停机坪光圈", "无", new float[] { 375.8f, 332.9f, 11.5f }) },
            { "HELI4", new MissionExtra("小海地直升机停机坪（Little Haiti）", "驾驶直升机进入停机坪光圈", "无", new float[] { -886.6f, 236.6f, 14.0f }) },
            { "BMXLOOP", new MissionExtra("BMX 特技场（Downtown 北侧，坐标约 -425,1410）", "骑着 BMX 或自行车进入场地标记区", "无", new float[] { -425.0f, 1410.0f, 10.5f }) },
            { "O4X4_1", new MissionExtra("海洋海滩北部（BEACH3 区域）", "驾驶 4x4 越野车进入海滩标记区", "无", new float[] { 507.4f, -308.8f, 13.0f }) },
            { "MULTI", new MissionExtra("海洋海滩多层停车场（Ocean Beach）", "驾驶高尔夫球车（Caddy）进入停车场标记区", "无", new float[] { 127.5f, -1157.5f, 30.0f }) },
            { "PIZZ", new MissionExtra("披萨店（三处：市中心西 / 小海地 / 海洋海滩北）", "驾驶披萨外卖摩托（Pizza Boy）进入任意披萨店门口标记区", "无", new float[] { -904.1f, 808.7f, 11.0f, -1028.7f, 88.6f, 11.2f, 413.8f, 97.7f, 10.9f }) },
            { "RCHELY1", new MissionExtra("Escobar 国际机场西侧（Top Fun 厢式车旁）", "进入 Top Fun 车旁的 RC 直升机触发点，按提示开始", "无", new float[] { -1235.1f, -1235.7f, 10.0f }) },
            { "RC_RACE", new MissionExtra("罪恶角东北（Top Fun 厢式车旁）", "进入 Top Fun 车旁的 RC 赛车触发点，按提示开始", "无", new float[] { 718.5f, 701.4f, 10.0f }) },
            { "RC_PLNE", new MissionExtra("罪恶角北部商场附近（Top Fun 厢式车旁）", "进入 Top Fun 车旁的 RC 飞机触发点，按提示开始", "无", new float[] { 307.9f, 1254.6f, 27.6f }) },
            { "COKRUN", new MissionExtra("船厂码头（Viceport 维斯特港）", "购买船厂后，驾驶船进入码头标记区", "购买船厂", new float[] { -585.8f, -1506.8f, 5.0f }) },
        };

        public static MissionExtra Get(MissionDef m)
        {
            if (m == null) return null;
            MissionExtra e;
            return Map.TryGetValue(m.OfferScript, out e) ? e : null;
        }
    }
}
