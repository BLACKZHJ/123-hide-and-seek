using UnityEngine;
using System.Collections.Generic;
using static HideAndSeek.StreetForm;

namespace HideAndSeek.Editor
{
    public static partial class ParcelStreetLayout
    {
        static void DressMarket(GameObject[] models)
        {
            var root = new GameObject("Market props").transform;
            void Put(StreetForm kind,float x,float z,float yaw=0,float y=0)
                => Place(models[(int)kind],root,x,z,yaw,y);

            Put(Parcel,7.08f,2.6f,-9);
            Put(Pallet,-7.85f,-31.6f,4,.72f); Put(Parcel,-6.6f,-31.65f,12,.72f);
            Put(FlatCart,-4.65f,-33.3f,-9); Put(Cone,-5.1f,-35.3f);
            Put(GrainSack,-6.10f,-28.5f,19); Put(GrainSack,-7.02f,-28.45f,5);
            Put(ABoard,-5.75f,-26.9f,56); Put(WheelieBin,7.1f,-27.2f,-75);
            Put(FlowerPot,-8.65f,-11.3f); Put(FlowerPot,-8.6f,-10.5f,23);
            Put(Bucket,-8.5f,-9.8f,17);
            Put(Stool,-8.1f,-7.65f,11,2.8f); Put(CarryLantern,-8.18f,-8.6f,0,2.8f);
            Put(UmbrellaStand,-8.2f,4.3f,10); Put(WickerBasket,-7.8f,6.2f,19);
            Put(Steamer,1.35f,3.05f,0,1.19f); Put(TeaKettle,.50f,4.65f,18,1.19f);
            Put(Thermos,3.05f,5.5f,0,1.19f); Put(CarryLantern,2.92f,6.5f,18,1.19f);
            Put(Stool,-.62f,5.25f,-7); Put(Stool,-.73f,6.20f,23);
            Put(ABoard,2.9f,1.7f,-9); Put(UmbrellaStand,4.2f,6.35f); Put(PickleJar,4.16f,4.4f,11);
            Put(DialScale,9.1f,-7.35f,-4,.98f); Put(Parcel,10.6f,-7.35f,2,.98f);
            Put(ProduceCrate,7.7f,-6.55f,5); Put(FlatCart,11.48f,-1.0f,-80);
            Put(WheelieBin,14.12f,-.55f,-80); Put(Cone,14.6f,6.2f);
            Put(Pallet,15.65f,14.0f,-5,-1.4f); Put(ProduceCrate,15.25f,16.1f,5,-1.4f);
            Put(GrainSack,15.9f,16.9f,13,-1.4f); Put(PickleJar,10.1f,18.6f,7,-1.4f);
            Put(Bucket,10.6f,17.65f,0,-1.4f);
            Put(WickerBasket,7.75f,29.6f,13); Put(Watermelon,7.26f,30.2f,-8);
            Put(Watermelon,7.95f,30.63f,21); Put(DialScale,8.4f,30.0f,-20);
            Put(PickleJar,8.52f,32.9f); Put(TeaKettle,-8.6f,24.2f,-25);
            Put(Steamer,-8.8f,25.05f,8); Put(Thermos,-8.35f,23.7f);
            ValidatePlacement(root);
        }

        static void ValidatePlacement(Transform root)
        {
            Physics.SyncTransforms();
            var errors = new List<string>();
            foreach (Transform prop in root)
            {
                var box = prop.GetComponent<BoxCollider>();
                if (!box) continue;
                var center = prop.TransformPoint(box.center);
                foreach (var other in Physics.OverlapBox(center,box.size/2-Vector3.one*.005f,prop.rotation))
                    if (other != box)
                        errors.Add($"{prop.name} at {prop.position} overlaps {other.name}");
                if (!Physics.Raycast(prop.position+Vector3.up*.03f,Vector3.down,.065f))
                    errors.Add($"Unsupported {prop.name} at {prop.position}");
            }
            if (errors.Count > 0) throw new System.InvalidOperationException(string.Join("\n",errors));
        }
    }
}
