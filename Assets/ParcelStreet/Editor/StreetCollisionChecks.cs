using System;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HideAndSeek.Editor
{
    public static partial class ParcelStreetLayout
    {
        // Batch-mode regression checks on the serialized scenes, not the builder inputs.
        public static void CheckStreetCollision()
        {
            void Support(Vector3 top, string owner)
            {
                if (!Physics.Raycast(top + Vector3.up*.06f, Vector3.down, out var hit, .12f, 1<<8) ||
                    hit.collider.name != owner || hit.normal.y < .8f)
                    throw new InvalidOperationException($"Missing support on {owner} at {top}");
            }
            void Clearance(Vector3 feet, float height)
            {
                if (Physics.BoxCast(feet + Vector3.up*.37f, new Vector3(.25f,.32f,.25f),
                    Vector3.up, out var hit, Quaternion.identity, height, 1<<8))
                    throw new InvalidOperationException($"Blocked takeoff at {feet}: {hit.collider.name}");
            }
            void Boundary(float x, float z)
            {
                foreach (var dir in new[]{Vector3.left,Vector3.right,Vector3.forward,Vector3.back})
                {
                    float inner = dir.x == 0 ? z : x;
                    var origin = dir*(inner-2) + Vector3.up*10;
                    if (!Physics.Raycast(origin,dir,out var hit,2,1<<8) ||
                        hit.collider.name != "Perimeter air walls" || hit.distance > 1.99f)
                        throw new InvalidOperationException($"Perimeter not inside wall: {dir}");
                }
            }
            EditorSceneManager.OpenScene(Road);
            Physics.SyncTransforms();
            Boundary(14.88f,52.5f);
            var barn = GameObject.Find("Village-granary").transform;
            Support(barn.TransformPoint(new Vector3(-4.22f,1.12f,-3.08f)),barn.name);
            Support(barn.TransformPoint(new Vector3(-4.05f,2.06f,-3.08f)),barn.name);
            Clearance(barn.TransformPoint(new Vector3(-4.05f,2.06f,-3.08f)),1.55f);
            Support(barn.TransformPoint(new Vector3(-3.58f,3.65f,-3.08f)),barn.name);
            EditorSceneManager.OpenScene(MarketScene);
            Physics.SyncTransforms();
            Boundary(18.275f,52.825f);
            foreach (var sample in new[]{new Vector2(-13.65f,0),new Vector2(14.8f,0),new Vector2(17,16)})
            {
                var dir=Vector3.right*Mathf.Sign(sample.x);
                var origin=new Vector3(sample.x,8,sample.y)-dir*2;
                if (!Physics.Raycast(origin,dir,out var hit,2,1<<8) || hit.collider.name != "Yard air walls")
                    throw new InvalidOperationException($"Exposed yard wall at {sample}");
            }
            foreach (var top in new[]{new Vector3(-6,3.42f,-24),new Vector3(-6.5f,3.37f,22),
                new Vector3(6.6f,3.47f,-24.3f),new Vector3(6.55f,3.42f,28)})
            {
                Support(top,"Market-shop-backs");
                if (Physics.CheckBox(top+Vector3.up,new Vector3(.3f,.9f,.3f),Quaternion.identity,1<<8))
                    throw new InvalidOperationException($"Blocked interior wall top at {top}");
            }
            Support(new Vector3(7.7f,1.32f,-8.9f),"Market-sorting-hall");
            Support(new Vector3(7.7f,2.26f,-8.67f),"Market-sorting-hall");
            Clearance(new Vector3(7.7f,2.26f,-8.67f),1.4f);
            Support(new Vector3(7.7f,3.56f,-8.15f),"Market-sorting-hall");
            for (int seam=0;seam<8;seam++)
                Support(new Vector3(-.65f+(seam-3.5f)*.42f,2.74f,-28),"South spice stall");
            Debug.Log("Street collision checks passed");
        }
    }
}
