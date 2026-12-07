using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HideAndSeek.Editor
{
    public static partial class ParcelStreetLayout
    {
        public const string MarketScene = "Assets/Whitebox/LanternMarket.unity";

        // Coordinates are in street space. Each section shares the original painted atlas.
        sealed class MarketSection
        {
            public readonly StreetMesh mesh = new();
            readonly List<Bounds> solids = new();

            public void Block(float x,float y,float z,float w,float h,float d,int tile)
            {
                mesh.Box(x,y,z,w,h,d,tile);
                solids.Add(new Bounds(new Vector3(x,y+h/2,z), new Vector3(w,h,d)));
            }

            public void Finish(string name, Material mat,bool followMesh=false)
            {
                var obj = Section("Market-"+name,mesh,mat,Vector3.zero);
                if(followMesh) { SolidMesh(obj); return; }
                foreach (var b in solids)
                    Solid(obj,b.center.x,b.min.y,b.center.z,b.size.x,b.size.y,b.size.z);
            }
        }

        static void MarketGround(Material mat)
        {
            var s = new MarketSection();
            s.Block(0,-1.7f,0,38,.3f,108,Stone);
            s.Block(-5,-1.4f,0,28,1.4f,108,Paving);
            s.Block(18,-1.4f,0,2,1.4f,108,Paving);
            s.Block(13,-1.4f,-23.5f,8,1.4f,61,Paving);
            s.Block(13,-1.4f,39.5f,8,1.4f,29,Paving);
            for (int i=0;i<7;i++)
            {
                float height=(7-i)*.175f;
                s.Block(13,-1.4f,7.3f+i*.6f,3.4f,height,.6f,Stone);
                s.Block(13,-1.4f,24.7f-i*.6f,3.4f,height,.6f,Stone);
            }
            for (int i=0;i<2;i++) s.Block(8.85f,0,11+i*9,.32f,.78f,6,Brick);
            const float sideWallX = 18.65f, endWallZ = 53.1f;
            foreach (int side in new[]{-1,1})
            {
                s.Block(side*sideWallX,0,0,.6f,2.8f,106,Brick);
                s.Block(side*sideWallX,2.8f,0,.75f,.15f,106,Cream);
                s.Block(0,0,side*endWallZ,37,3.2f,.55f,Stone);
            }
            PaveLane(s.mesh,BazaarLane,3.1f,Stone);
            s.mesh.Box(0,.012f,36,2.5f,.005f,2,Amber);
            for (int x=-3;x<=3;x++) s.mesh.Box(x,.012f,-36,.5f,.005f,1.3f,Sage);
            s.Finish("courts",mat);
            AddPerimeterColliders(sideWallX-.375f, endWallZ-.275f);
        }

        static void MarketFrontages(Material mat)
        {
            MarketShop(4,-9,-30,-90,.98f,mat);
            MarketShop(2,-9.4f,-9,-90,.83f,mat);
            MarketShop(1,-9.4f,6,-90,.84f,mat);
            MarketShop(5,-11,24,-90,.93f,mat);
            MarketShop(3,-8.5f,42,-90,1,mat);
            MarketShop(3,8,-32,90,1.1f,mat);
            MarketShop(4,9,-17,90,.83f,mat);
            MarketShop(1,10,34,90,.88f,mat);
            MarketShop(6,0,49,0,1,mat);
            MarketShop(7,0,-49,180,1,mat);

            // Close the outer strips and turn them back toward the square at the shop yards.
            var s=new MarketSection();
            var boundary = new GameObject("Yard air walls");
            void Yard(int side,float inner,float outer,float z,float length,float height,bool perimeter=false)
            {
                float x=side*(inner+outer)/2;
                s.Block(x,0,z,outer-inner,height,length,Brick);
                s.mesh.Box(x,height,z,outer-inner+.08f,.12f,length+.09f,Stone);
                if (perimeter) Solid(boundary,x,-2,z,outer-inner+.16f,34,length+.16f);
            }
            Yard(-1,13.65f,18.6f,0,105,3.25f,perimeter:true);
            Yard(1,14.8f,18.6f,-23.5f,58,3.25f,perimeter:true);
            Yard(1,17,18.6f,16,21,3.25f,perimeter:true);
            Yard(1,14.8f,18.6f,39.5f,26,3.25f,perimeter:true);
            Yard(-1,5.55f,13.9f,-24,1.45f,3.3f);
            Yard(-1,6.05f,13.9f,22,1.3f,3.25f);
            Yard(1,6.15f,15,-24.3f,1.4f,3.35f);
            Yard(1,6.1f,15,28,1.4f,3.3f);
            s.Finish("shop-backs",mat,true);
        }

        static void CoveredWalk(Material mat)
        {
            var s=new MarketSection();
            for(int i=0;i<16;i++)
            {
                float height=(i+1)*.175f;
                s.Block(-7,0,-20.75f+i*.5f,2.6f,height,.5f,Stone);
                s.Block(-7,0,17.75f-i*.5f,2.6f,height,.5f,Stone);
            }
            s.Block(-7,2.62f,-8.5f,3.8f,.18f,9,Teal);
            s.Block(-7,2.62f,-1.5f,2.6f,.18f,5,Timber);
            s.Block(-7,2.62f,5.5f,3.8f,.18f,9,Teal);
            for(int z=-12;z<=9;z+=3)
            {
                if(z==-3 || z==0) continue;
                s.Block(-8.6f,0,z,.14f,2.62f,.14f,Frame);
                s.Block(-5.35f,0,z,.14f,2.62f,.14f,Frame);
                s.mesh.Box(-7,2.49f,z,3.6f,.13f,.13f,Steel);
                s.mesh.Box(-7,2.8f,z,3.7f,.012f,.045f,Sage);
            }
            foreach(float x in new[]{-8.23f,-5.77f})
            {
                s.Block(x,2.8f,-1.5f,.1f,.72f,5,Timber);
                s.mesh.Box(x,3.52f,-1.5f,.15f,.08f,5,Wood);
            }
            s.Block(-7,0,-31,3.4f,.72f,4,Timber);
            for(int i=0;i<3;i++) s.Block(-7,0,-34.25f+i*.5f,2,.18f*(i+1),.5f,Stone);
            // Window shelves above the original walk provide a second lookout.
            s.mesh.Box(-8.64f,4.32f,6.2f,1.55f,.19f,2.12f,Teal);
            foreach(float z in new[]{5.4f,7.0f})
                s.mesh.Limb(new(-9.38f,2.95f,z),new(-8.3f,4.32f,z),.065f,.065f,Timber);
            s.Finish("covered-walk",mat,true);
        }

        static void MarketShop(int id,float x,float z,float yaw, float widthScale, Material mat)
        {
            var obj=new GameObject("Shop-"+id);
            obj.AddComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Art+"Shop-"+id+".asset");
            obj.AddComponent<MeshRenderer>().sharedMaterial=mat;
            SolidMesh(obj);
            obj.transform.SetPositionAndRotation(new Vector3(x,0,z),Quaternion.Euler(0,yaw,0));
            obj.transform.localScale=new Vector3(widthScale,1,1);
        }

        static void TeaCounter(Material mat,SceneHosts hosts)
        {
            var s = new MarketSection();
            foreach(float z in new[]{-8f,.8f}) s.Block(9.6f,0,z,7.6f,3.3f,.35f,Sage);
            foreach (int side in new[]{-1,1})
            {
                float z = side < 0 ? -8.30f : 1.10f;
                float facing = side < 0 ? 0 : 180;
                hosts.PlaceAt(StreetForm.PlankDoor,new(11.3f,0,z),facing);
                hosts.PlaceAt(StreetForm.LatticeWindow,new(7.7f,1.32f,z),facing);
                s.Block(7.7f,1.18f,z+side*.34f,1.45f,.14f,.72f,Stone);
                s.Block(7.7f,2.15f,z+side*.19f,1.32f,.11f,.5f,Timber);
            }
            foreach(float x in new[]{5.95f,13.25f})
                foreach(float z in new[]{-6.5f,-.7f}) s.Block(x,0,z,.35f,3.3f,2.8f,Cream);
            s.Block(9.6f,3.3f,-3.6f,8.1f,.26f,9.2f,Teal);
            s.mesh.Box(5.7f,2.62f,-3.6f,.15f,.62f,4.4f,Frame,-1,6);
            foreach(float z in new[]{-7.35f,.15f})
            {
                s.Block(10,.05f,z,3.8f,.85f,.65f,Timber);
                s.Block(10,.9f,z,4,.08f,.78f,Wood);
            }
            s.Block(1.85f,0,4.8f,3.6f,1.1f,4.4f,Timber);
            s.Block(1.85f,1.1f,4.8f,3.85f,.09f,4.6f,Wood);
            foreach(float x in new[]{.15f,3.55f})
                foreach(float z in new[]{2.7f,6.9f}) s.Block(x,1.14f,z,.14f,1.64f,.14f,Timber);
            s.Block(1.85f,2.78f,4.8f,4.25f,.18f,5.15f,Clay);
            for(int i=0;i<9;i++)
                s.mesh.Box(-.04f+i*.47f,2.58f,2.24f,.47f,.21f,.10f,i%2==0 ? Clay : Cream);
            // A sorting bench beside the canopy over the delivery door.
            Rack(s.mesh,8.9f,2.45f,1.62f,2.1f,1.75f);
            s.Block(11.2f,2.48f,1.99f,2.25f,.16f,2.15f,Teal);
            foreach(float x in new[]{10.45f,11.95f})
                s.mesh.Limb(new(x,1.95f,1),new(x,2.48f,2.8f),.07f,.07f,Timber);
            s.Finish("sorting-hall",mat,true);
        }

        static void Lanterns(Material mat,SceneHosts hosts)
        {
            var s=new MarketSection();
            foreach(float z in new[]{-28f,-12f,12f,30f})
            {
                foreach(float x in new[]{-5.1f,5.1f}) s.Block(x,0,z,.19f,4.9f,.19f,Timber);
                for(int i=0;i<8;i++)
                {
                    float x=-5.1f+i*1.275f;
                    float Wire(float n) => 4.25f+.025f*n*n;
                    s.mesh.Limb(new Vector3(x,Wire(x),z),new Vector3(x+1.275f,Wire(x+1.275f),z),.024f,.024f,Steel,5);
                    if(i%2==0) continue;
                    hosts.PlaceAt(StreetForm.FestoonLantern,new(x,Wire(x)-.84f,z));
                }
            }
            foreach(var p in new[]{new Vector2(5.1f,-24),new(-4.8f,22),new(5.8f,34),new(-12,30)})
            {
                s.Block(p.x,0,p.y,1.15f,.52f,1.15f,Brick);
                s.mesh.Box(p.x,.49f,p.y,1.24f,.12f,1.24f,Cream);
                s.mesh.Box(p.x,.61f,p.y,.94f,.03f,.94f,Timber);
                s.mesh.Taper(p.x,.64f,p.y,.12f,.084f,1.53f,Timber,8);
                s.mesh.Taper(p.x,1.84f,p.y,.53f,.94f,.63f,DarkLeaf,9);
                s.mesh.Taper(p.x,2.47f,p.y,.94f,.62f,.75f,Leaf,9);
                s.mesh.Taper(p.x,3.22f,p.y,.62f,.18f,.31f,Lime,9);
                s.Block(p.x,.6f,p.y,.23f,1.6f,.23f,Timber);
            }
            s.Finish("lanterns",mat,true);
        }

        [MenuItem("Hide and Seek/Rebuild lantern market")]
        public static void BakeMarket()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Art+"StreetPaint.mat");
            var props=System.Enum.GetNames(typeof(StreetForm))
                .Select(name=>AssetDatabase.LoadAssetAtPath<GameObject>(Art+name+".prefab")).ToArray();
            var hosts=new SceneHosts(StreetMap.Market,props);
            MarketGround(mat);
            MarketFrontages(mat);
            CoveredWalk(mat);
            TeaCounter(mat,hosts);
            Lanterns(mat,hosts);
            Vendor(mat,props,"South spice stall",-.65f,-28,Clay,true);
            Vendor(mat,props,"Produce stall",.7f,-15,Leaf,false);
            Vendor(mat,props,"Tea lane stall",-1.45f,-4,Teal,true);
            Vendor(mat,props,"Basket stall",-.65f,15,Amber,false);
            Vendor(mat,props,"North fruit stall",.65f,26,Clay,true);
            DressMarket(props);
            hosts.Finish();
            CheckLane(BazaarLane);
            EditorSceneManager.SaveScene(scene,MarketScene);
            if (!EditorBuildSettings.scenes.Any(s=>s.path==MarketScene))
                EditorBuildSettings.scenes=EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(MarketScene,true)).ToArray();
            AssetDatabase.SaveAssets();
        }
    }
}
