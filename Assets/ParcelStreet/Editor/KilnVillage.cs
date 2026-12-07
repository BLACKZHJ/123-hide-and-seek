using UnityEngine;
using static HideAndSeek.StreetForm;

namespace HideAndSeek.Editor
{
    public static partial class ParcelStreetLayout
    {
        static readonly Vector2[] VillagePath = {
            new(1,-52),new(1,-42),new(0,-36),new(.2f,-31),new(-3.3f,-25),new(-5.6f,-20),
            new(-5.8f,-13),new(-4.3f,-7),new(.1f,-1),new(4.2f,6),new(4.9f,12),new(3,19),
            new(-1.2f,24),new(-3,29),new(0,36),new(1,43),new(1,52)
        };

        static GameObject VillageStructure(string name, StreetMesh mesh, Material mat, float x=0,float z=0,float yaw=0)
        {
            var go=Section(name,mesh,mat,new Vector3(x,0,z),yaw);
            SolidMesh(go);
            return go;
        }

        static void VillageHouse(SceneHosts hosts,string name,Material mat,float x,float z,float yaw,
            float w,float d,float h,int plaster,int roof,bool dryingRacks=false)
        {
            var m=new StreetMesh();
            m.Box(0,0,0,w,h,d,plaster);
            m.Box(0,0,0,w+.08f,.36f,d+.08f,Stone);
            m.Gable(w+.12f,d+.24f,h,1.4f,roof,plaster);
            m.Box(0,h+1.35f,0,.15f,.13f,d+.3f,Frame);
            void Mount(StreetForm form, Vector3 local, float facing)
                => hosts.PlaceAt(form,new Vector3(x,0,z)+Quaternion.Euler(0,yaw,0)*local,yaw+facing);
            for(int side=-1;side<=1;side+=2)
            {
                float face=side*(d/2+.16f);
                Mount(PlankDoor,new(-w*.19f,0,face),side<0 ? 0 : 180);
                Mount(LatticeWindow,new(w*.21f,1.11f,face),side<0 ? 0 : 180);
                m.Box(w*.21f,1.02f,face,1.3f,.09f,.25f,Wood);
                for(int j=-1;j<=1;j++)
                {
                    Mount(LatticeWindow,new(side*(w/2+.10f),1.12f,j*d*.28f),-side*90);
                    if (j == -1)
                    {
                        float sill = side*(w/2+.37f);
                        m.Box(sill,1.02f,j*d*.28f,.74f,.1f,1.32f,Stone);
                        m.Box(side*(w/2+.24f),1.96f,j*d*.28f,.48f,.1f,1.26f,Timber);
                    }
                }
                m.Box(side*(w/2-.1f),0,-d/2-.045f,.14f,h,.14f,Timber);
            }
            if(dryingRacks)
            {
                float rackX=w/2+1.75f;
                // A long workbench and the little loading canopy belong to different walls.
                Rack(m,rackX,-1.65f,1.65f,1.65f,2.75f);
                float endZ=.72f;
                if(h>3)
                {
                    m.Box(rackX,2.45f,endZ,1.95f,.14f,1.65f,roof);
                    foreach(float dz in new[]{-.55f,.55f})
                        m.Limb(new(w/2,1.95f,endZ+dz),new(rackX+.65f,2.45f,endZ+dz),.08f,.08f,Timber);
                }
                m.Box(w/2+.46f,h-.14f,endZ,1.17f,.14f,3.3f,roof);
            }
            VillageStructure(name,m,mat,x,z,yaw);
        }

        static void VillageGround(Material mat)
        {
            var ground=new StreetMesh();
            ground.Box(0,-.32f,0,72,.32f,135,Sage);
            // A worn earth track broadens into the well yard and the pottery apron.
            for (int i=1;i<VillagePath.Length;i++)
            {
                var a=VillagePath[i-1]; var b=VillagePath[i];
                float Width(Vector2 p) => 3.1f+1.35f*Mathf.Exp(-Mathf.Pow((p.y+14)/6,2))
                    +2.7f*Mathf.Exp(-Mathf.Pow((p.y-32)/5,2));
                ground.PavingPanel(a,b,Width(a),Width(b),.008f,Paving);
            }
            ground.Box(-1.4f,0,8,8,.006f,13,Stone);
            ground.Box(-7,0,-13,7,.006f,8,Stone);
            ground.Box(2.8f,0,35,11,.006f,10,Paving);
            ground.Box(0,.009f,36,2,.006f,1.55f,Amber);
            var go=Section("Village-earth",ground,mat,Vector3.zero);
            Solid(go,0,-.32f,0,72,.32f,135);
        }

        static void Kiln(Material mat)
        {
            var m=new StreetMesh();
            m.Taper(0,0,0,2.95f,2.95f,.68f,Brick,18);
            m.Taper(0,.68f,0,2.95f,2.66f,1.25f,Clay,18);
            m.Taper(0,1.93f,0,2.66f,1.89f,1.12f,Brick,18);
            m.Taper(0,3.05f,0,1.89f,.78f,.7f,Clay,18);
            m.Taper(0,3.75f,0,.78f,.6f,.22f,Brick);
            m.Taper(-1.3f,.2f,2,1.02f,.64f,6.6f,Brick,8);
            m.Taper(-1.3f,6.8f,2,.77f,.77f,.27f,Frame,8);
            m.Box(0,0,-2.83f,2.3f,1.7f,.68f,Brick);
            m.Box(0,.13f,-3.19f,1.3f,1.07f,.07f,Rubber);
            m.Box(0,.14f,-3.24f,.87f,.21f,.05f,Orange);
            VillageStructure("Village-climbing-kiln",m,mat,-1,10,-13);
        }

        static void Well(Material mat)
        {
            var m=new StreetMesh();
            m.Taper(0,0,0,1.35f,1.35f,.21f,Stone,12);
            m.Taper(0,.21f,0,1.02f,1.08f,.85f,Brick,12);
            m.Taper(0,1.06f,0,1.14f,1.14f,.15f,Stone,12);
            m.Taper(0,1.21f,0,.80f,.80f,.015f,DarkLeaf,12);
            foreach(float x in new[]{-1.13f,1.13f}) m.Box(x,.2f,0,.14f,2.5f,.18f,Timber);
            m.Box(0,2.62f,0,2.65f,.17f,.2f,Wood);
            m.Box(.33f,1.22f,0,.035f,1.42f,.035f,Wood);
            VillageStructure("Village-well",m,mat,-2.25f,-14,12);
        }

        static void DryingYard(Material mat)
        {
            var rack=new StreetMesh();
            foreach(float x in new[]{-2.6f,2.6f})
                rack.Box(x,0,0,.14f,3.05f,.16f,Timber);
            rack.Box(0,2.88f,0,5.55f,.14f,.17f,Wood);
            VillageStructure("Village-dye-line",rack,mat,3.6f,28);
            for(int i=0;i<3;i++)
            {
                var cloth=new StreetMesh();
                cloth.Box(0,-1.57f,0,1.4f,1.57f,.04f,i==1 ? Teal : Cream);
                for(int j=0;j<3;j++) cloth.Box(0,-1.5f+j*.12f,-.024f,1.4f,.045f,.012f,i==1 ? White : Clay);
                var panel=Section("Village-hanging-cloth-"+i,cloth,mat,new Vector3(1.95f+i*1.62f,2.89f,28));
                var breeze=panel.AddComponent<StreetDisplay>();
                breeze.swingDegrees=13+i*3;
                breeze.period=4.3f+i*.36f;
                breeze.phaseOffset=i*.17f;
            }
        }

        static void Garden(Material mat,SceneHosts hosts)
        {
            var m=new StreetMesh();
            void Tree(float x,float z,float scale,bool bearsFruit=true)
            {
                m.Taper(x,0,z,.25f*scale,.14f*scale,2.4f*scale,Timber,7);
                m.Taper(x,1.6f*scale,z,.7f*scale,1.6f*scale,1.38f*scale,DarkLeaf,8);
                m.Taper(x,2.98f*scale,z,1.6f*scale,.29f*scale,1.25f*scale,Leaf,8);
                m.Taper(x+.74f*scale,2.05f*scale,z+.15f,.79f*scale,.16f*scale,1.55f*scale,Lime,7);
                if (bearsFruit)
                    for (int i=0;i<3;i++)
                    {
                        float angle=(i*120+z)*Mathf.Deg2Rad;
                        var limb=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*scale;
                        var stem=new Vector3(x,2.05f*scale,z)+limb*1.34f;
                        m.Limb(new(x,1.52f*scale,z),stem,.075f,.024f,Timber,7);
                        hosts.PlaceAt(Persimmon,stem-Vector3.up*.35f,i*120);
                    }
            }
            Tree(-8,-31,1.3f); Tree(10.3f,-18,1.1f); Tree(-10.5f,3,1.6f);
            Tree(9.5f,18,1.35f); Tree(-7.8f,34,1.3f); Tree(9,40,1.15f);
            for(int side=-1;side<=1;side+=2)
                for(int i=0;i<12;i++)
                    Tree(side*(16.5f+Mathf.Sin(i*2.3f)*1.5f),-51+9*i,1.35f+.35f*Mathf.Sin(i),false);
            // Fired bricks stacked in courses with open ends for inspecting the fuel yard.
            for(int row=0;row<5;row++)
                for(int j=0;j<5;j++)
                    hosts.PlaceAt(KilnBrick,new(-4.9f+(.22f*(row%2))+j*.76f,row*.24f,15.3f));
            for(int row=0;row<4;row++)
                for(int j=0;j<6;j++)
                    hosts.PlaceAt(Firewood,new(-7+j*.33f,row*.33f,8.3f));
            for(int j=0;j<4;j++)
            {
                int plants=j==1 ? 3 : 8;
                float length=plants*.86f+.12f;
                m.Box(7+j*1.38f,0,-29.5f+length/2,1.02f,.19f,length,Timber);
                for(int k=0;k<plants;k++)
                    hosts.PlaceAt(GardenCabbage,new(7+j*1.38f,.19f,-29+k*.86f),k*79+j*13);
            }
            const float sideWallX = 15.2f, endWallZ = 52.8f;
            foreach(float side in new[]{-1f,1f})
            {
                m.Box(side*sideWallX,0,0,.64f,2.4f,106,Stone);
                m.Box(0,0,side*endWallZ,30.6f,2.5f,.6f,Brick);
            }
            VillageStructure("Village-orchards-and-yard-walls",m,mat);
            AddPerimeterColliders(sideWallX-.32f, endWallZ-.30f);
        }

        static void BuildKilnVillage(Material mat,GameObject[] models)
        {
            VillageGround(mat);
            var hosts = new SceneHosts(StreetMap.ParcelStreet,models);
            VillageHouse(hosts,"Village-gatehouse",mat,-8,-42,16,6.3f,9,3.3f,Cream,Frame);
            VillageHouse(hosts,"Village-granary",mat,2.6f,-22,-12,7.3f,11,3.6f,Brick,Clay,true);
            VillageHouse(hosts,"Village-well-house",mat,-11.3f,-15,9,5.7f,13,3.1f,Cream,Frame);
            VillageHouse(hosts,"Village-potters-home",mat,-7,0,-28,7.8f,8.3f,3.45f,Sage,Frame);
            VillageHouse(hosts,"Village-glaze-house",mat,9.6f,5,8,6.2f,13,4.1f,Cream,Teal);
            VillageHouse(hosts,"Village-wood-store",mat,-8.9f,21,-24,6.1f,9.8f,2.75f,Wood,Clay,true);
            VillageHouse(hosts,"Village-weavers",mat,4.7f,24,21,5.2f,5.5f,3.2f,Cream,Frame);
            VillageHouse(hosts,"Village-north-barn",mat,3.8f,45,83,6.1f,13.4f,4.3f,Brick,Frame);
            Kiln(mat); Well(mat); DryingYard(mat); Garden(mat,hosts);
            var root=new GameObject("Village household goods").transform;
            void Put(StreetForm kind,float x,float z,float yaw=0) => Place(models[(int)kind],root,x,z,yaw);
            void AtBay(string house,StreetForm form,float x,float z)
            {
                var facade=GameObject.Find(house).transform;
                var at=facade.TransformPoint(new Vector3(x,0,z));
                Put(form,at.x,at.z,facade.eulerAngles.y);
            }
            AtBay("Village-granary",GrainSack,5.4f,-3.78f);
            AtBay("Village-wood-store",Parcel,4.8f,-3.78f);
            Put(FlatCart,-4.9f,-36,24); Put(GrainSack,-6,-35.2f); Put(GrainSack,-6.7f,-35.4f,12);
            Put(WickerBasket,4,-32); Put(Watermelon,4.9f,-32); Put(ProduceCrate,5,-30.8f);
            Put(HandTruck,-1.7f,-25,15); Put(Parcel,-1.9f,-23.7f); Put(Pallet,-2.8f,-21.4f);
            Put(Bucket,-3.6f,-12.55f); Put(FlowerPot,-7.8f,-16.5f); Put(FlowerPot,-7.8f,-17.6f);
            Put(Stool,-7.4f,-10.7f); Put(TeaKettle,-6.85f,-9.2f); Put(Thermos,-7,-10.25f);
            Put(PickleJar,-3.7f,5.7f); Put(PickleJar,-4.6f,6); Put(ToolChest,-4.4f,8.1f);
            Put(StepLadder,-4.9f,11.3f,12); Put(ABoard,6.6f,12.9f,38);
            Put(DialScale,6.8f,14); Put(WheelieBin,10.4f,13.4f);
            Put(Stool,2.1f,29); Put(WickerBasket,3.6f,29); Put(Bucket,4.65f,29.4f);
            Put(CarryLantern,-5.8f,34.1f); Put(ProduceCrate,6.6f,36.7f);
            Stock(models,"Granary sacks",5.8f,-34.3f,GrainSack,WickerBasket,GrainSack);
            Stock(models,"Unfired ware",-5.9f,13,PickleJar,FlowerPot,PickleJar);
            Stock(models,"Weavers baskets",5.4f,33,WickerBasket,ProduceCrate,WickerBasket);
            // Part-filled baskets on the vegetable plot, seed sacks and a cart under the eaves.
            Put(WickerBasket,6.05f,-29); Put(Bucket,6.45f,-31.45f,22);
            Put(ProduceCrate,7.4f,-30.55f,-13); Put(Watermelon,8.15f,-30.7f); Put(Watermelon,8.6f,-30.3f);
            Put(GrainSack,1.2f,-29.6f,52); Put(GrainSack,2.0f,-29.35f,19);
            Put(Pallet,4.3f,-28.7f,16); Put(FlatCart,-4.45f,-28.4f,25);
            Put(Parcel,-2.4f,-39.2f,8); Put(CarryLantern,-3.15f,-38.8f);
            // Water jars and washed pots waiting their turn at the well.
            Put(Bucket,-1.15f,-12.25f,12); Put(PickleJar,-.55f,-13.1f,-32);
            Put(PickleJar,-.5f,-14.05f,25); Put(Stool,-2.45f,-16.05f,8);
            Put(FlowerPot,-7.7f,-14.3f); Put(FlowerPot,-7.5f,-13.55f,16);
            Put(WickerBasket,-7.25f,-8.35f,18);
            // Finished ware outside the glaze house and tools near the fuel stack.
            Put(PickleJar,6.45f,10.45f,16); Put(FlowerPot,6.6f,9.55f);
            Put(FlowerPot,6.1f,8.65f,-18); Put(ProduceCrate,6.4f,11.55f,15);
            Put(Bucket,-4.4f,9.6f); Put(HandTruck,-6.85f,10.75f,68);
            Put(PickleJar,-3.4f,4.9f,8); Put(FlowerPot,-2.65f,5.1f,21);
            // Bundles for the drying yard and goods ready to load at the northern barn.
            Put(WickerBasket,6.35f,28.9f,-10); Put(WickerBasket,6.9f,29.55f,16);
            Put(Stool,2.45f,30.15f,20); Put(Thermos,3.05f,30.35f);
            Put(FlatCart,5.45f,38.6f,-20); Put(Parcel,6.85f,38.25f,8);
            Put(GrainSack,1.6f,39.65f); Put(GrainSack,2.35f,39.45f,24);
            Stock(models,"Kiln packing baskets",-.4f,17.1f,WickerBasket,PickleJar,ProduceCrate);
            Stock(models,"Water carriers",-1.1f,-8.75f,Bucket,PickleJar,Bucket);
            Stock(models,"Barn deliveries",-4.5f,38,Parcel,GrainSack,WickerBasket);
            ValidatePlacement(root);
            hosts.Finish();
            CheckLane(VillagePath);
        }
    }
}
