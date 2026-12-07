using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HideAndSeek.Editor
{
    public static partial class ParcelStreetLayout
    {
        public static void AuditBuildings()
        {
            int total=0, rays=0, fittings=0, failures=0;
            foreach (var path in new[]{Road,MarketScene})
            {
                var scene=EditorSceneManager.OpenScene(path);
                Physics.SyncTransforms();
                foreach (var root in scene.GetRootGameObjects())
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.GetComponent<StreetDisplay>()) continue;
                    if (PrefabUtility.IsPartOfPrefabInstance(filter))
                    {
                        // Doors and windows are possessable, so their proxy is intentionally a box.
                        string model=filter.sharedMesh ? filter.sharedMesh.name : "";
                        if(model==nameof(StreetForm.PlankDoor) || model==nameof(StreetForm.LatticeWindow))
                        {
                            var box=filter.GetComponent<BoxCollider>();
                            var body=filter.sharedMesh.bounds;
                            var hull=box ? new Bounds(box.center,box.size+Vector3.one*.002f) : default;
                            if(!box || !box.enabled || box.isTrigger || box.gameObject.layer!=8 ||
                                !hull.Contains(body.min) || !hull.Contains(body.max))
                                throw new InvalidOperationException($"Invalid {model} collision at {filter.transform.position}");
                            fittings++;
                        }
                        continue;
                    }
                    var obj=filter.gameObject;
                    var colliders=obj.GetComponents<Collider>().Where(c=>c.enabled && !c.isTrigger).ToArray();
                    total++;
                    if (!filter.sharedMesh || !obj.activeInHierarchy || obj.layer!=8 || colliders.Length==0)
                    {
                        Debug.LogError($"Building audit: {path} {obj.name}: missing mesh or active scenery collider");
                        failures++; continue;
                    }
                    var mesh=filter.sharedMesh;
                    if(obj.TryGetComponent<MeshCollider>(out var skin) && (skin.sharedMesh!=mesh || skin.convex))
                        throw new InvalidOperationException($"Collision mesh differs from {obj.name}");
                    var vertices=mesh.vertices.Select(filter.transform.TransformPoint).ToArray();
                    var indices=mesh.triangles;
                    var bounds=filter.GetComponent<Renderer>().bounds;
                    var issues=new List<string>();
                    int misses=0;
                    for (int axis=0;axis<3;axis++)
                    {
                        int u=(axis+1)%3,v=(axis+2)%3;
                        const float pitch=.20f;
                        int nu=Mathf.Max(1,Mathf.CeilToInt(bounds.size[u]/pitch));
                        int nv=Mathf.Max(1,Mathf.CeilToInt(bounds.size[v]/pitch));
                        float du=bounds.size[u]/nu,dv=bounds.size[v]/nv;
                        // Avoid repeatedly grazing a shared triangle edge on integer-aligned walls.
                        float u0=bounds.min[u]+du*.437f,v0=bounds.min[v]+dv*.573f;
                        var low=Enumerable.Repeat(float.PositiveInfinity,nu*nv).ToArray();
                        var high=Enumerable.Repeat(float.NegativeInfinity,nu*nv).ToArray();
                        // Rasterize both sides of the render mesh independently of PhysX cooking and winding.
                        for (int t=0;t<indices.Length;t+=3)
                        {
                            var a=vertices[indices[t]];var b=vertices[indices[t+1]];var c=vertices[indices[t+2]];
                            var ab=b-a;var ac=c-a;
                            float det=ab[u]*ac[v]-ab[v]*ac[u];
                            if (Mathf.Abs(det)<.000001f) continue;
                            int lastU=Mathf.Min(nu-1,Mathf.FloorToInt((Mathf.Max(a[u],b[u],c[u])-u0)/du));
                            int lastV=Mathf.Min(nv-1,Mathf.FloorToInt((Mathf.Max(a[v],b[v],c[v])-v0)/dv));
                            for (int j=Mathf.Max(0,Mathf.CeilToInt((Mathf.Min(a[v],b[v],c[v])-v0)/dv));j<=lastV;j++)
                            for (int i=Mathf.Max(0,Mathf.CeilToInt((Mathf.Min(a[u],b[u],c[u])-u0)/du));i<=lastU;i++)
                            {
                                float x=u0+i*du-a[u],y=v0+j*dv-a[v];
                                float p=(x*ac[v]-y*ac[u])/det,q=(ab[u]*y-ab[v]*x)/det;
                                if (p<-.000001f || q<-.000001f || p+q>1.000001f) continue;
                                float depth=a[axis]+p*ab[axis]+q*ac[axis];int k=j*nu+i;
                                low[k]=Mathf.Min(low[k],depth); high[k]=Mathf.Max(high[k],depth);
                            }
                        }
                        for (int j=0;j<nv;j++) for(int i=0;i<nu;i++) for(int sign=-1;sign<=1;sign+=2)
                        {
                            Vector3 origin=default,dir=default;
                            origin[u]=u0+i*du;origin[v]=v0+j*dv;
                            origin[axis]=sign>0 ? bounds.min[axis]-.2f : bounds.max[axis]+.2f;dir[axis]=sign;
                            float expected=sign>0?low[j*nu+i]:high[j*nu+i];
                            float nearest=float.PositiveInfinity;
                            foreach(var collider in colliders)
                                if(collider.Raycast(new Ray(origin,dir),out var hit,bounds.size[axis]+.4f))
                                    nearest=Mathf.Min(nearest,hit.distance);
                            rays++;
                            if(float.IsInfinity(expected) && float.IsInfinity(nearest)) continue;
                            if(Mathf.Abs((expected-origin[axis])*sign-nearest)<=.035f) continue;
                            misses++;
                            if(issues.Count<3) issues.Add($"{origin:F3} dir {dir} mesh={expected:F3} physics={origin[axis]+nearest*sign:F3}");
                        }
                    }
                    if(misses>0){failures++; Debug.LogError($"Building audit: {obj.name} at {obj.transform.position}: {misses} mismatches: {string.Join("; ",issues)}");}
                    if(obj.name.EndsWith(" stall",StringComparison.Ordinal))
                    {
                        // A continuous canopy must stop upward motion, but not fill the display bay below it.
                        var center=obj.transform.TransformPoint(new Vector3(0,1.9f,0));
                        if(!colliders.Any(c=>c.Raycast(new Ray(center,Vector3.up),out var h,.74f) && h.distance>.68f) ||
                            colliders.Any(c=>c.Raycast(new Ray(center-Vector3.right*2,Vector3.right),out _,4)))
                            throw new InvalidOperationException($"Invalid canopy or filled display bay at {obj.name}");
                    }
                }
                if(path==MarketScene)
                {
                    foreach(var center in new[]{new Vector3(-7,1.1f,-4),new Vector3(5.95f,1.1f,-3.6f)})
                        if(Physics.CheckBox(center,new Vector3(.34f,.88f,.34f),Quaternion.identity,1<<8))
                            throw new InvalidOperationException($"Blocked passage at {center}");
                }
            }
            Debug.Log($"Building audit: {total} structures, {fittings} door/window fixtures, {rays} rays, {failures} failures");
            if(failures!=0) throw new InvalidOperationException("Building collision audit failed");
            CheckStreetCollision();
        }
    }
}
