using UnityEngine;
using System;
using System.Collections.Generic;
using static HideAndSeek.StreetForm;

namespace HideAndSeek
{
    public enum StreetMap : byte { Random, ParcelStreet, Market }

    public sealed class MapFormPools
    {
        public IReadOnlyList<StreetForm> Items { get; }
        public IReadOnlyList<StreetForm> Scenery { get; }

        internal MapFormPools(StreetForm[] items, StreetForm[] scenery)
        {
            Items = Array.AsReadOnly(items);
            Scenery = Array.AsReadOnly(scenery);
        }

        public StreetForm DrawItem(int previous = -1)
        {
            int skip = -1;
            for (int i = 0; i < Items.Count; i++)
                if ((int)Items[i] == previous) { skip = i; break; }
            int draw = UnityEngine.Random.Range(0, Items.Count - (skip >= 0 ? 1 : 0));
            return Items[skip >= 0 && draw >= skip ? draw + 1 : draw];
        }
    }

    public static class StreetMaps
    {
        static readonly MapFormPools VillagePools = new(
            new[] { Parcel, ProduceCrate, FlatCart, Stool, Bucket, GrainSack, FlowerPot, Thermos,
                Pallet, HandTruck, ToolChest, StepLadder, ABoard, DialScale, WheelieBin, TeaKettle,
                WickerBasket, CarryLantern, PickleJar, Watermelon },
            new[] { GardenCabbage, Persimmon, PlankDoor, LatticeWindow, KilnBrick, Firewood });
        static readonly MapFormPools MarketPools = new(
            new[] { Parcel, Cone, WheelieBin, ProduceCrate, FlatCart, Stool, Bucket, GrainSack,
                ABoard, FlowerPot, Thermos, Pallet, Steamer, TeaKettle, DialScale, WickerBasket,
                CarryLantern, PickleJar, Watermelon, UmbrellaStand },
            new[] { FestoonLantern, PlankDoor, LatticeWindow });

        public static MapFormPools Pools(StreetMap map) => map switch {
            StreetMap.ParcelStreet => VillagePools,
            StreetMap.Market => MarketPools,
            _ => throw new ArgumentOutOfRangeException(nameof(map), "Resolve the map before selecting forms.")
        };
        public static readonly string[] Choices = { "随机地图", "青禾窑村", "灯棚里市集" };
        public static string Scene(StreetMap map) => map == StreetMap.Market ? "LanternMarket" : "M1Road";
        public static string Title(StreetMap map) => Choices[(int)map];
        public static StreetMap Draw(StreetMap choice) => choice == StreetMap.Random
            ? (StreetMap)UnityEngine.Random.Range(1, Choices.Length) : choice;
    }
}
