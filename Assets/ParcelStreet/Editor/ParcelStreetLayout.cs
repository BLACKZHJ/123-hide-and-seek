using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HideAndSeek.Editor
{
    public static partial class ParcelStreetLayout
    {
        const string Art = "Assets/ParcelStreet/";
        const string Road = "Assets/Whitebox/M1Road.unity";
        const string Room = "Assets/Whitebox/M1Room.unity";
        const int Asphalt=16, Paving=17, Cream=18, Brick=19, Sage=20, Stone=21, Frame=22,
            Teal=23, White=24, Amber=25, Clay=26, Glass=27, Wood=28, Tape=29, Timber=30,
            Steel=31, Leaf=32, DarkLeaf=33, Lime=34, Rubber=36, Blue=37, Yellow=38, Orange=39;

        static T Save<T>(string file, T value) where T : UnityEngine.Object
        {
            string path = Art + file;
            var old = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!old)
            {
                AssetDatabase.CreateAsset(value, path);
                return value;
            }
            EditorUtility.CopySerialized(value, old);
            EditorUtility.SetDirty(old);
            UnityEngine.Object.DestroyImmediate(value);
            return old;
        }

        static GameObject Section(string name, StreetMesh geometry, Material mat, Vector3 at, float yaw=0)
        {
            var obj = new GameObject(name);
            obj.AddComponent<MeshFilter>().sharedMesh = Save(name+".asset", geometry.Finish(name));
            obj.AddComponent<MeshRenderer>().sharedMaterial = mat;
            obj.transform.SetPositionAndRotation(at, Quaternion.Euler(0,yaw,0));
            return obj;
        }

        static void SolidMesh(GameObject owner)
        {
            owner.layer=8;
            owner.AddComponent<MeshCollider>().sharedMesh=owner.GetComponent<MeshFilter>().sharedMesh;
        }

        // A timber rack has a usable deck, visible frame and open space beneath.
        static void Rack(StreetMesh m,float x,float z,float top,float width,float depth)
        {
            float plank=width/5;
            for(int i=0;i<5;i++)
                m.Box(x+(i-2)*plank,top-.12f,z,plank-.008f,.12f,depth,Wood);
            foreach(float side in new[]{-1,1})
            {
                float px=x+side*(width/2-.11f);
                m.Box(px,top-.24f,z,.14f,.12f,depth,Timber);
                foreach(float end in new[]{-1,1})
                    m.Box(px,0,z+end*(depth/2-.11f),.13f,top-.18f,.13f,Timber);
            }
        }

        static void Solid(GameObject owner, float x,float y,float z,float width,float height,float depth)
        {
            owner.layer = 8;
            var box = owner.AddComponent<BoxCollider>();
            box.center = new Vector3(x,y+height/2,z);
            box.size = new Vector3(width,height,depth);
        }

        // Inputs are the innermost visible edges, including wall caps.
        static void AddPerimeterColliders(float sideX, float endZ)
        {
            var walls = new GameObject("Perimeter air walls");
            const float thickness = .5f, bottom = -2f, top = 32f;
            sideX -= thickness/2;
            endZ -= thickness/2;
            foreach (int side in new[] { -1, 1 })
            {
                Solid(walls, side * sideX, bottom, 0, thickness, top - bottom, 2 * endZ + thickness);
                Solid(walls, 0, bottom, side * endZ, 2 * sideX + thickness, top - bottom, thickness);
            }
        }

        static StreetMesh Prop(int kind)
        {
            var m = new StreetMesh();
            switch (kind)
            {
                case 0: // A sealed parcel with label, seam and wrapping tape.
                    m.Box(0,0,0,.78f,.66f,.66f,Wood,13,13);
                    m.Box(0,.66f,0,.105f,.007f,.66f,Tape);
                    break;
                case 1:
                    m.Box(0,0,0,.51f,.07f,.51f,Rubber);
                    m.Taper(0,.07f,0,.222f,.143f,.26f,Orange);
                    m.Taper(0,.33f,0,.143f,.093f,.16f,White);
                    m.Taper(0,.49f,0,.093f,.031f,.2f,Orange);
                    break;
                case 2:
                    m.Box(0,.07f,0,.60f,.88f,.56f,Teal);
                    m.Box(0,.95f,-.015f,.65f,.085f,.63f,Frame);
                    m.Box(0,.56f,-.284f,.25f,.20f,.012f,White);
                    m.Box(0,.98f,.30f,.43f,.07f,.08f,Frame);
                    foreach (float x in new[]{-.23f,.23f})
                        m.Box(x,0,.22f,.10f,.17f,.15f,Rubber);
                    break;
                case 3:
                    m.Box(0,0,0,.80f,.08f,.59f,Teal);
                    foreach (int sign in new[]{-1,1})
                    {
                        for (int r=0;r<3;r++)
                        {
                            m.Box(0,.09f+r*.12f,sign*.27f,.79f,.09f,.053f,Sage);
                            m.Box(sign*.37f,.09f+r*.12f,0,.052f,.09f,.53f,Sage);
                        }
                        foreach (int end in new[]{-1,1})
                            m.Box(sign*.37f,.04f,end*.265f,.073f,.4f,.076f,Teal);
                    }
                    break;
            }
            return m;
        }

        static GameObject[] MakeProps(Material mat)
        {
            var names = System.Enum.GetNames(typeof(StreetForm));
            Vector3[] sizes = {new(.78f,.67f,.66f), new(.51f,.69f,.51f),new(.65f,1.05f,.64f),new(.8f,.44f,.59f)};
            var prefabs = new GameObject[names.Length];
            for (int i=0;i<names.Length;i++)
            {
                var geometry = i < sizes.Length ? Prop(i) : Goods((StreetForm)i);
                var obj = Section(names[i],geometry,mat,Vector3.zero);
                var bounds = obj.GetComponent<MeshFilter>().sharedMesh.bounds;
                // Players rotate about the centre of a box with its base at local y=0.
                Vector3 s = i < sizes.Length ? sizes[i] : new Vector3(
                    2*Mathf.Max(-bounds.min.x,bounds.max.x), bounds.max.y,
                    2*Mathf.Max(-bounds.min.z,bounds.max.z));
                Solid(obj,0,0,0,s.x,s.y,s.z);
                prefabs[i] = PrefabUtility.SaveAsPrefabAsset(obj,Art+names[i]+".prefab");
                UnityEngine.Object.DestroyImmediate(obj);
            }
            return prefabs;
        }

        static void Place(GameObject prefab, Transform group,float x,float z,float yaw=0,float y=0)
        {
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab,group);
            obj.transform.SetPositionAndRotation(new Vector3(x,y,z),Quaternion.Euler(0,yaw,0));
            PrefabUtility.RecordPrefabInstancePropertyModifications(obj.transform);
        }

        sealed class SceneHosts
        {
            readonly MapFormPools pools;
            readonly GameObject[] models;
            readonly Transform root;

            public SceneHosts(StreetMap map, GameObject[] models)
            {
                pools = StreetMaps.Pools(map);
                this.models = models;
                root = new GameObject("地图场景宿主").transform;
            }

            public void PlaceAt(StreetForm form, Vector3 at, float yaw = 0)
            {
                if (!pools.Scenery.Contains(form))
                    throw new System.ArgumentException($"Unconfigured scene host {form}.");
                Place(models[(int)form], root, at.x, at.z, yaw, at.y);
            }

            public void Finish()
            {
                // Loose goods include stock bays, counter displays and hand-placed items.
                var meshes = models.Select(model => model.GetComponent<MeshFilter>().sharedMesh).ToArray();
                foreach (var group in root.gameObject.scene.GetRootGameObjects())
                {
                    if (group.transform == root) continue;
                    foreach (var filter in group.GetComponentsInChildren<MeshFilter>())
                    {
                        int form = System.Array.IndexOf(meshes,filter.sharedMesh);
                        if (form >= 0 && !pools.Items.Contains((StreetForm)form))
                            throw new System.InvalidOperationException($"{filter.name} is outside this map's item pool.");
                    }
                }
                root.SetAsLastSibling();
            }
        }

        [MenuItem("Hide and Seek/Rebuild parcel street")]
        public static void Bake()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var atlas=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"StreetAtlas.png");
            var importer=(TextureImporter)AssetImporter.GetAtPath(Art+"StreetAtlas.png");
            if(importer.maxTextureSize!=4096)
            {
                importer.maxTextureSize=4096;
                importer.SaveAndReimport();
                atlas=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"StreetAtlas.png");
            }
            var painted=new Material(Shader.Find("Universal Render Pipeline/Lit")) {name="Street paint"};
            painted.SetTexture("_BaseMap",atlas);
            painted.SetFloat("_Smoothness",.13f);
            var mat=Save("StreetPaint.mat",painted);
            var props=MakeProps(mat);
            BuildKilnVillage(mat,props);
            EditorSceneManager.SaveScene(scene,Road);
            EditorSceneManager.OpenScene(Room,OpenSceneMode.Single);
            var view=UnityEngine.Object.FindFirstObjectByType<M1View>();
            view.streetProps=props;
            view.policeBody=Save("PoliceOfficer.asset",PoliceModel.Officer().Finish("Police officer"));
            view.policeSidearm=Save("PoliceSidearm.asset",PoliceModel.Pistol().Finish("Officer pistol"));
            view.policeHand=Save("PoliceHand.asset",PoliceModel.Hands().Finish("Officer sidearm"));
            view.policeMaterial=mat;
            view.eye.backgroundColor=new Color(.62f,.80f,.85f);
            var sun=UnityEngine.Object.FindFirstObjectByType<Light>();
            sun.color=new Color(1,.935f,.82f);
            sun.intensity=1.55f;
            sun.transform.rotation=Quaternion.Euler(58,-32,0);
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.77f,.85f,.94f);
            RenderSettings.ambientEquatorColor=new Color(.62f,.68f,.65f);
            RenderSettings.ambientGroundColor=new Color(.48f,.44f,.37f);
            EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
            EditorSceneManager.SaveScene(view.gameObject.scene);
            AssetDatabase.SaveAssets();
        }


    }
}
