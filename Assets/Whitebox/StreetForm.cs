namespace HideAndSeek
{
    // Values are prefab indices and travel over the network.
    public enum StreetForm
    {
        Parcel, Cone, WheelieBin, ProduceCrate, FlatCart, Stool, Bucket, GrainSack,
        ABoard, FlowerPot, Thermos, Pallet, HandTruck, CableReel, ToolChest,
        SpareTyre, StepLadder, MailBag, BookStand, RoadBarrier, Steamer, TeaKettle,
        DialScale, WickerBasket, CarryLantern, PickleJar, Watermelon, UmbrellaStand,
        GardenCabbage, Persimmon, PlankDoor, LatticeWindow, FestoonLantern, KilnBrick, Firewood
    }

    public static class StreetForms
    {
        public static readonly string[] Names = {
            "纸箱", "路锥", "垃圾桶", "周转筐", "平板推车", "木凳", "水桶", "米袋",
            "立式招牌", "盆花", "暖水瓶", "木托盘", "搬运车", "电缆盘", "工具箱",
            "备胎", "人字梯", "邮袋", "书架", "施工围栏", "蒸笼", "茶壶",
            "台秤", "提篮", "提灯", "腌菜坛", "西瓜", "雨伞架",
            "青菜", "柿子", "木门", "格窗", "串灯笼", "窑砖", "柴段"
        };
    }
}
