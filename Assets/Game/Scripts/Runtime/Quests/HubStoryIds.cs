public static class HubStoryIds
{
    public const string Arrival = "hub_arrival", Testimony = "hub_testimony";
    public const string OpeningRescue = "hub_opening_rescue", OpeningEscort = "hub_opening_escort";
    public const string MountainArea = "hub_mountain_rescue", MountainEnemy = "hub_mountain_enemy";
    public const string MountainZone = "OpeningMountainPath", VillageGate = "hub_village_gate";
    public const string Soyun = "hub_soyun", Resident = "hub_refugee";
    public const string ResidentRescue = "hub_resident_rescued", ResidentLeft = "hub_resident_left";
    public static string Hunt(int number) => "hub_hunt_" + number;
    public static string Area(int number) => "hub_area_" + number;
    public static string Monster(int number) => "hub_enemy_" + number;
    /// <summary>1지역(Stage1) 안 사냥터 입구. 사냥터는 씬이 아니라 같은 씬의 Zone_Hunt1~4 다.</summary>
    public static string HuntSpawn(int number) => "hunt_" + number;
    public static string Zone(int number) => "Zone_Hunt" + number;
    public static string ReturnSpawn(int number) => "from_hunt_" + number;
    public const string Elder = "hub_elder", Hayeon = "hub_hayeon", Rescue = "hub_child_rescued";
    /// <summary>소윤을 두고 떠난 선택. Choice 목표는 Rescue 로 함께 채운다.</summary>
    public const string RescueLeft = "hub_child_left";
    public const string Boss = "hub_ash_king", Ending = "hub_isle1_report", BossScene = "AshKingArena", BossReturn = "from_ash_king";
}
