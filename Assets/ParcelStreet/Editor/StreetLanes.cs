using UnityEngine;

namespace HideAndSeek.Editor
{
    public static partial class ParcelStreetLayout
    {
        // x and z along the centre of the walkable paving, including both street ends.
        static readonly Vector2[] BazaarLane = {
            new(0,-48), new(0,-36), new(2.5f,-28), new(2.5f,-25), new(-2.7f,-16),
            new(-2.7f,-13), new(2.1f,-4), new(2.1f,-2), new(-2.6f,3), new(-2.6f,8),
            new(2.7f,15), new(2.7f,18), new(-2.8f,25), new(-2.8f,28), new(0,36), new(0,48)
        };

        static void PaveLane(StreetMesh mesh, Vector2[] lane, float width, int tile)
        {
            // Short paving panels follow bends and keep the atlas pattern at street scale.
            for (int i = 1; i < lane.Length; i++)
            {
                Vector2 start = lane[i-1], end = lane[i];
                int panels = Mathf.CeilToInt((end.y-start.y)/2);
                for (int k = 0; k < panels; k++)
                {
                    var a = Vector2.Lerp(start,end,(float)k/panels);
                    var b = Vector2.Lerp(start,end,(k+1f)/panels);
                    mesh.PavingPanel(a,b,width,.009f,tile);
                }
            }
        }

        static void CheckLane(Vector2[] lane)
        {
            Physics.SyncTransforms();
            var obstructions = new System.Collections.Generic.Dictionary<string, Vector3>();
            for (int i=1; i<lane.Length; i++)
            {
                int steps = Mathf.CeilToInt(Vector2.Distance(lane[i-1],lane[i])*3);
                for (int k=0; k<=steps; k++)
                {
                    var at = Vector2.Lerp(lane[i-1],lane[i],(float)k/steps);
                    if (at.y < M1GameState.StartZ || at.y > M1GameState.Mark.z) continue;
                    var foot = new Vector3(at.x,0,at.y);
                    foreach(var hit in Physics.OverlapCapsule(foot+Vector3.up*.7f,foot+Vector3.up*1.35f,.65f,1<<8))
                        obstructions.TryAdd(hit.name,foot);
                }
            }
            if (obstructions.Count>0)
                throw new System.InvalidOperationException("Obstructed walking lane: "+string.Join(", ",obstructions));
        }

        static void Stock(GameObject[] models, string name, float x, float z, params StreetForm[] forms)
        {
            var stock = new GameObject(name).AddComponent<StreetStock>();
            Vector2[] slots = {new(-1.13f,-.68f), new(.14f,-.65f), new(1.1f,.55f), new(-.61f,.66f)};
            for (int i=0; i<forms.Length; i++)
                Place(models[(int)forms[i]],stock.transform,x+slots[i].x,z+slots[i].y,i*17-14);
            stock.sparePosition = new GameObject("Spare bay").transform;
            stock.sparePosition.SetParent(stock.transform);
            stock.sparePosition.SetPositionAndRotation(new Vector3(x+slots[3].x,0,z+slots[3].y),Quaternion.Euler(0,-8,0));
            ValidatePlacement(stock.transform);
        }

        static void Vendor(Material mat, GameObject[] models, string name, float x, float z, int dye, bool blind)
        {
            var mesh = new StreetMesh();
            const float w=3.3f, depth=2;
            mesh.Box(0,0,0,w-.2f,.96f,depth-.14f,Timber);
            mesh.Box(0,.96f,0,w,.12f,depth,Wood);
            foreach (float end in new[]{-1.54f,1.54f})
                foreach (float side in new[]{-.89f,.89f}) mesh.Box(end,1.08f,side,.09f,1.57f,.10f,Timber);
            for (int i=0;i<9;i++)
            {
                int stripe=i%3==0 ? Cream : dye;
                float sx=(i-4)*.42f;
                mesh.Box(sx,2.61f,0,.42f,.13f,2.52f,stripe);
                mesh.Box(sx,2.39f,-1.19f,.42f,.24f,.08f,stripe);
            }
            var stall = Section(name,mesh,mat,new Vector3(x,0,z));
            // A continuous solid canopy avoids internal edges between fabric stripes.
            Solid(stall,0,0,0,w-.2f,.96f,depth-.14f);
            Solid(stall,0,.96f,0,w,.12f,depth);
            Solid(stall,0,2.61f,0,9*.42f,.13f,2.52f);
            Solid(stall,0,2.39f,-1.19f,9*.42f,.24f,.08f);
            foreach (float end in new[]{-1.54f,1.54f})
                foreach (float side in new[]{-.89f,.89f}) Solid(stall,end,1.08f,side,.09f,1.57f,.10f);
            var displayGoods = dye switch {
                Teal => new[]{StreetForm.Steamer, StreetForm.TeaKettle, StreetForm.Steamer},
                Amber => new[]{StreetForm.WickerBasket, StreetForm.DialScale, StreetForm.WickerBasket},
                Clay when z<0 => new[]{StreetForm.PickleJar, StreetForm.WickerBasket, StreetForm.PickleJar},
                _ => new[]{StreetForm.Watermelon, StreetForm.DialScale, StreetForm.Watermelon}
            };
            var goods = new GameObject(name+" counter goods").transform;
            for (int i=0; i<displayGoods.Length; i++)
                Place(models[(int)displayGoods[i]],goods,x+i-1,z-.15f,i*32,1.08f);
            ValidatePlacement(goods);
            if (blind)
            {
                var cloth = new StreetMesh();
                for (int i=0;i<7;i++)
                    cloth.Box((i-3)*.39f,-1.44f,0,.391f,1.44f,.038f,i%3==0 ? Cream : dye);
                cloth.Box(0,-1.47f,0,2.84f,.065f,.07f,Wood);
                var curtain = Section(name+"-blind",cloth,mat,new Vector3(x,2.56f,z+.83f));
                var motion = curtain.AddComponent<StreetDisplay>();
                motion.shortestHeight = .12f;
                motion.period = 13;
                motion.phaseOffset = Mathf.Repeat(z*.17f,1);
            }
            float stockZ = dye == Teal ? z-2.65f : z+2.65f;
            Stock(models,name+" stock",x,stockZ,StreetForm.WickerBasket,StreetForm.ProduceCrate,StreetForm.GrainSack);
        }
    }
}
