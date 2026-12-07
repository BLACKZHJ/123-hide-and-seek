using UnityEngine;

namespace HideAndSeek.Editor
{
    internal static class PoliceModel
    {
        const int Navy=48, Shirt=49, Cap=50, Skin=51, Badge=52, Steel=53, Dark=55, Highlight=56;

        static void Sidearm(StreetMesh m,Vector3 at)
        {
            float x=at.x,y=at.y,z=at.z;
            m.Box(x,y+.021f,z+.060f,.045f,.036f,.198f,Steel);
            m.Box(x,y+.053f,z+.062f,.040f,.010f,.196f,Highlight);
            m.Box(x,y+.001f,z+.055f,.043f,.022f,.174f,Dark);
            m.Limb(new(x,y-.088f,z-.031f),new(x,y+.013f,z-.007f),.025f,.026f,Dark,8);
            m.Box(x,y-.033f,z+.048f,.012f,.038f,.007f,Dark);
            m.Box(x,y-.034f,z+.022f,.012f,.007f,.056f,Dark);
            m.Box(x,y+.059f,z+.146f,.009f,.009f,.012f,Dark);
            foreach(float s in new[]{-.013f,.013f})
                m.Box(x+s,y+.059f,z-.026f,.009f,.011f,.012f,Dark);
        }

        public static StreetMesh Pistol()
        {
            var m = new StreetMesh();
            Sidearm(m,Vector3.zero);
            return m;
        }

        public static StreetMesh Hands()
        {
            var m=new StreetMesh();
            m.Limb(new(.107f,-.141f,-.23f),new(.026f,-.069f,-.05f),.062f,.039f,Shirt);
            m.Limb(new(.033f,-.075f,-.065f),new(.021f,-.064f,-.043f),.042f,.040f,Navy);
            m.Limb(new(.021f,-.064f,-.043f),new(.018f,-.031f,-.008f),.037f,.031f,Skin);
            Sidearm(m,Vector3.zero);
            for(int i=0;i<3;i++)
                m.Limb(new(.027f,-.032f-i*.017f,-.006f),new(-.014f,-.033f-i*.017f,.012f),.010f,.009f,Skin);
            m.Limb(new(.031f,-.019f,-.016f),new(.029f,-.010f,.051f),.010f,.008f,Skin);
            return m;
        }

        public static StreetMesh Officer()
        {
            var m=new StreetMesh();
            foreach(float side in new[]{-1f,1f})
            {
                float x=side*.115f;
                m.Box(x,0,.045f,.19f,.145f,.31f,Dark);
                m.Limb(new(x,.11f,0),new(x,.87f,0),.089f,.117f,Navy);
                m.Box(x*.9f,1.24f,.115f,.093f,.074f,.018f,Shirt);
                m.Box(x*.9f,1.30f,.13f,.10f,.018f,.018f,Navy);
                m.Limb(new(side*.224f,1.39f,0),new(side*.265f,1.12f,.065f),.10f,.079f,Shirt);
            }
            m.Box(0,.81f,0,.43f,.59f,.25f,Shirt);
            m.Box(0,.86f,0,.45f,.076f,.268f,Dark);
            m.Box(0,.873f,.14f,.062f,.048f,.015f,Badge);
            m.Box(-.105f,1.325f,.14f,.052f,.062f,.018f,Badge);
            m.Box(0,1.105f,.139f,.035f,.26f,.015f,Cap);
            m.Box(0,1.395f,0,.15f,.09f,.15f,Skin);
            m.Limb(new(0,1.466f,0),new(0,1.698f,0),.111f,.138f,Skin,12);
            m.Box(0,1.55f,.11f,.044f,.052f,.04f,Skin);
            foreach(float x in new[]{-.05f,.05f}) m.Box(x,1.61f,.116f,.031f,.015f,.015f,Dark);
            m.Taper(0,1.685f,0,.147f,.166f,.086f,Cap);
            m.Taper(0,1.77f,0,.166f,.115f,.044f,Navy);
            m.Box(0,1.682f,.108f,.237f,.026f,.19f,Dark);
            m.Box(0,1.706f,.154f,.040f,.046f,.014f,Badge);
            m.Limb(new(.265f,1.12f,.065f),new(.137f,1.23f,.31f),.079f,.057f,Navy);
            m.Limb(new(-.265f,1.12f,.065f),new(-.216f,1.18f,.27f),.078f,.055f,Navy);
            m.Limb(new(.091f,1.219f,.292f),new(.111f,1.25f,.34f),.065f,.055f,Skin);
            m.Limb(new(-.216f,1.18f,.27f),new(-.213f,1.20f,.32f),.057f,.048f,Skin);
            return m;
        }
    }
}
