using System.Collections.Generic;
using UnityEngine;

namespace HideAndSeek.Editor
{
    // One mesh per street section; texture indices correspond to the panels in StreetAtlas.
    internal sealed class StreetMesh
    {
        readonly List<Vector3> vertices = new();
        readonly List<Vector2> uv = new();
        readonly List<int> indices = new();

        void Triangle(Vector3 a, Vector3 b, Vector3 c, int tile)
        {
            int first = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            float left = (tile % 4 * 512 + 4f) / 2048;
            float right = left + 504f / 2048;
            float top = 1 - (tile / 4 * 256 + 4f) / 4096;
            float bottom = top - 248f / 4096;
            uv.Add(new Vector2(left, bottom)); uv.Add(new Vector2(left, top));
            uv.Add(new Vector2(right, top));
            indices.Add(first); indices.Add(first+1); indices.Add(first+2);
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int tile)
        {
            int first = vertices.Count;
            Triangle(a,b,c,tile);
            vertices.Add(d);
            uv.Add(new Vector2(uv[first+2].x,uv[first].y));
            indices.Add(first); indices.Add(first+2); indices.Add(first+3);
        }

        public void Gable(float width,float depth,float eaves,float rise,int roof,int plaster)
        {
            float w=width/2, d=depth/2;
            Vector3 fl=new(-w,eaves,-d), fr=new(w,eaves,-d), ft=new(0,eaves+rise,-d);
            Vector3 bl=new(-w,eaves,d), br=new(w,eaves,d), bt=new(0,eaves+rise,d);
            Face(fl,bl,bt,ft,roof);
            Face(ft,bt,br,fr,roof);
            Triangle(fl,ft,fr,plaster);
            Triangle(br,bt,bl,plaster);
            Face(fl,fr,br,bl,plaster);
        }

        public void PavingPanel(Vector2 a, Vector2 b, float width, float y, int tile)
            => PavingPanel(a,b,width,width,y,tile);

        public void PavingPanel(Vector2 a, Vector2 b, float startWidth,float endWidth,float y,int tile)
        {
            Face(new(a.x-startWidth/2,y,a.y), new(b.x-endWidth/2,y,b.y),
                new(b.x+endWidth/2,y,b.y), new(a.x+startWidth/2,y,a.y), tile);
        }

        public void Box(float x, float y, float z, float w, float h, float depth, int tile,
            int front = -1, int side = -1)
        {
            var lo = new Vector3(x-w/2, y, z-depth/2);
            var hi = new Vector3(x+w/2, y+h, z+depth/2);
            Vector3 a = lo, b = new(lo.x,hi.y,lo.z), c = new(hi.x,hi.y,lo.z), d = new(hi.x,lo.y,lo.z);
            Vector3 e = new(lo.x,lo.y,hi.z), f = new(lo.x,hi.y,hi.z), g = hi, k = new(hi.x,lo.y,hi.z);
            Face(a,b,c,d,front < 0 ? tile : front); Face(k,g,f,e,tile);
            Face(e,f,b,a,side < 0 ? tile : side); Face(d,c,g,k,side < 0 ? tile : side);
            Face(b,f,g,c,tile); Face(e,a,d,k,tile);
        }

        public void Taper(float x,float y,float z,float lower,float upper,float height,int tile,int sides=12,
            int stripe=-1)
        {
            Vector3 center = new(x,y,z);
            var top = center + Vector3.up * height;
            for (int i=0; i<sides; i++)
            {
                float a = i * 2 * Mathf.PI / sides, b = ((i+1)%sides) * 2 * Mathf.PI / sides;
                Vector3 v = new(Mathf.Sin(a),0,Mathf.Cos(a)), w = new(Mathf.Sin(b),0,Mathf.Cos(b));
                Face(center+w*lower,top+w*upper,top+v*upper,center+v*lower,
                    stripe >= 0 && i%4 == 0 ? stripe : tile);
                Triangle(top,top+v*upper,top+w*upper,tile);
                Triangle(center,center+w*lower,center+v*lower,tile);
            }
        }

        public void OpenVessel(float lower,float upper,float height,int outside,int inside)
        {
            const int sides=16;
            var top=Vector3.up*height;
            for(int i=0;i<sides;i++)
            {
                float a=i*2*Mathf.PI/sides, b=((i+1)%sides)*2*Mathf.PI/sides;
                Vector3 v=new(Mathf.Sin(a),0,Mathf.Cos(a)), w=new(Mathf.Sin(b),0,Mathf.Cos(b));
                var innerV=top+v*(upper-.023f);
                var innerW=top+w*(upper-.023f);
                var footV=Vector3.up*.025f+v*(lower-.023f);
                var footW=Vector3.up*.025f+w*(lower-.023f);
                Face(w*lower,top+w*upper,top+v*upper,v*lower,outside);
                Face(top+v*upper,top+w*upper,innerW,innerV,outside);
                Face(footV,innerV,innerW,footW,inside);
                Triangle(Vector3.up*.025f,footV,footW,inside);
                Triangle(Vector3.zero,w*lower,v*lower,outside);
            }
        }

        public void Limb(Vector3 a, Vector3 b, float radiusA, float radiusB, int tile, int sides=10)
        {
            var axis=(b-a).normalized;
            var right=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f ? Vector3.forward : Vector3.up).normalized;
            var forward=Vector3.Cross(axis,right);
            for(int i=0;i<sides;i++)
            {
                float u=i*2*Mathf.PI/sides, v=((i+1)%sides)*2*Mathf.PI/sides;
                var p=right*Mathf.Cos(u)+forward*Mathf.Sin(u);
                var q=right*Mathf.Cos(v)+forward*Mathf.Sin(v);
                Face(a+q*radiusA,b+q*radiusB,b+p*radiusB,a+p*radiusA,tile);
                Triangle(b,b+p*radiusB,b+q*radiusB,tile);
                Triangle(a,a+q*radiusA,a+p*radiusA,tile);
            }
        }

        public Mesh Finish(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.SetUVs(0, uv);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
