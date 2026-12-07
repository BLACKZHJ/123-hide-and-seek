using UnityEngine;
using static HideAndSeek.StreetForm;

namespace HideAndSeek.Editor
{
    public static partial class ParcelStreetLayout
    {
        static StreetMesh Goods(StreetForm kind)
        {
            var m = new StreetMesh();
            void Bar(float x,float y,float z,float xx,float yy,float zz,float r,int tile)
                => m.Limb(new Vector3(x,y,z),new Vector3(xx,yy,zz),r,r,tile,10);
            void Drum(float y,float bottom,float top,float height,int tile)
                => m.Taper(0,y,0,bottom,top,height,tile,16);
            void Handle(float x,float y,float z,float halfWidth,float height,int tile,float radius=.025f)
            {
                Bar(x-halfWidth,y,z,x-halfWidth,y+height*.72f,z,radius,tile);
                Bar(x-halfWidth,y+height*.72f,z,x-halfWidth*.65f,y+height,z,radius,tile);
                Bar(x-halfWidth*.65f,y+height,z,x+halfWidth*.65f,y+height,z,radius,tile);
                Bar(x+halfWidth*.65f,y+height,z,x+halfWidth,y+height*.72f,z,radius,tile);
                Bar(x+halfWidth,y+height*.72f,z,x+halfWidth,y,z,radius,tile);
            }
            int[] signs = {-1,1};
            switch (kind)
            {
                case FlatCart:
                    m.Box(0,.16f,0,.68f,.09f,1.09f,Blue);
                    foreach (int x in signs)
                    {
                        foreach (int z in signs)
                            Bar(x*.22f,.09f,z*.4f,x*.30f,.09f,z*.4f,.09f,Rubber);
                        Bar(x*.26f,.25f,.44f,x*.26f,.86f,.48f,.028f,Steel);
                    }
                    Bar(-.26f,.86f,.48f,.26f,.86f,.48f,.035f,Frame);
                    break;
                case Stool:
                    m.Box(0,.40f,0,.49f,.075f,.39f,Wood);
                    foreach (int x in signs)
                    {
                        foreach (int z in signs)
                            Bar(x*.21f,.025f,z*.16f,x*.16f,.42f,z*.12f,.033f,Timber);
                        Bar(x*.19f,.19f,-.14f,x*.19f,.19f,.14f,.024f,Timber);
                    }
                    break;
                case Bucket:
                    m.OpenVessel(.18f,.235f,.355f,Blue,Frame);
                    Handle(0,.33f,0,.22f,.22f,Steel,.012f);
                    break;
                case MailBag:
                    m.Box(0,0,0,.58f,.38f,.28f,DarkLeaf);
                    m.Box(0,.22f,-.144f,.55f,.19f,.035f,Sage);
                    m.Box(.14f,.17f,-.169f,.047f,.13f,.021f,Timber);
                    m.Box(-.15f,.27f,-.167f,.115f,.065f,.013f,Cream);
                    Handle(0,.39f,0,.25f,.28f,Timber,.022f);
                    break;
                case GrainSack:
                    Drum(0,.22f,.32f,.14f,Cream);
                    Drum(.14f,.32f,.29f,.37f,Cream);
                    Drum(.51f,.29f,.085f,.14f,Cream);
                    Drum(.65f,.09f,.09f,.04f,Timber);
                    Drum(.69f,.08f,.14f,.065f,Cream);
                    m.Box(0,.22f,-.30f,.23f,.17f,.024f,Clay);
                    break;
                case ABoard:
                    foreach (int x in signs)
                        foreach (int z in signs)
                            Bar(x*.29f,.015f,z*.25f,x*.29f,1.02f,z*.025f,.035f,Timber);
                    m.Box(0,.22f,-.12f,.56f,.75f,.075f,Frame);
                    for(int i=0;i<3;i++) m.Box(-.035f,.72f-i*.13f,-.162f,.34f-i*.055f,.024f,.012f,Cream);
                    break;
                case FlowerPot:
                    Drum(0,.155f,.226f,.29f,Clay);
                    Drum(.29f,.24f,.24f,.057f,Orange);
                    for (int i=0;i<7;i++)
                    {
                        float a=i*2.4f, x=.22f*Mathf.Cos(a), z=.22f*Mathf.Sin(a), h=.61f+.12f*(i%3);
                        Bar(0,.34f,0,x,h,z,.016f,DarkLeaf);
                        m.Taper(x*.55f,.46f,z*.55f,.09f,.016f,.12f,Leaf,6);
                        m.Taper(x,h-.035f,z,.04f,.08f,.06f,i%2==0 ? Amber : Clay,7);
                    }
                    break;
                case Thermos:
                    Drum(0,.13f,.15f,.055f,Frame);
                    Drum(.055f,.15f,.144f,.40f,Teal);
                    Drum(.455f,.144f,.09f,.07f,Teal);
                    Drum(.525f,.10f,.10f,.075f,Cream);
                    Bar(.13f,.39f,0,.215f,.36f,0,.022f,Timber);
                    Bar(.215f,.36f,0,.21f,.19f,0,.022f,Timber);
                    Bar(.21f,.19f,0,.13f,.17f,0,.022f,Timber);
                    break;
                case Pallet:
                    for(int i=-1;i<=1;i++) m.Box(i*.43f,0,0,.12f,.12f,.80f,Timber);
                    for(int i=-2;i<=2;i++) m.Box(0,.12f,i*.165f,1.10f,.058f,.137f,Wood);
                    break;
                case HandTruck:
                    m.Box(0,.035f,-.13f,.54f,.045f,.46f,Steel);
                    foreach (int x in signs)
                    {
                        Bar(x*.18f,.11f,.04f,x*.18f,1.12f,.18f,.026f,Orange);
                        Bar(x*.18f,1.12f,.18f,x*.18f,1.10f,.29f,.034f,Rubber);
                        Bar(x*.19f,.12f,.11f,x*.29f,.12f,.11f,.12f,Rubber);
                    }
                    foreach(float y in new[]{.28f,.57f,.85f})
                        m.Box(0,y,.045f+y*.12f,.37f,.044f,.04f,Orange);
                    break;
                case CableReel:
                    foreach (int x in signs)
                        Bar(x*.23f,.33f,0,x*.28f,.33f,0,.33f,Wood);
                    Bar(-.23f,.33f,0,.23f,.33f,0,.23f,Rubber);
                    for(int i=-3;i<=3;i++) Bar(i*.058f,.33f,0,i*.058f+.02f,.33f,0,.245f,Frame);
                    break;
                case ToolChest:
                    m.Box(0,0,0,.63f,.27f,.34f,Clay);
                    m.Box(0,.27f,0,.64f,.075f,.35f,Frame);
                    Handle(0,.345f,0,.14f,.09f,Rubber);
                    foreach(int x in signs) m.Box(x*.19f,.22f,-.18f,.055f,.096f,.015f,Steel);
                    break;
                case SpareTyre:
                    // A tyre lying flat, with an open centre and raised sidewalls.
                    for(int i=0;i<24;i++)
                    {
                        float a=i*Mathf.PI/12,b=(i+1)*Mathf.PI/12;
                        Bar(.26f*Mathf.Cos(a),.10f,.26f*Mathf.Sin(a),
                            .26f*Mathf.Cos(b),.10f,.26f*Mathf.Sin(b),.10f,Rubber);
                    }
                    break;
                case StepLadder:
                    foreach(int x in signs)
                        foreach(int z in signs) Bar(x*.24f,.015f,z*.36f,x*.24f,1.25f,0,.033f,Steel);
                    for(int i=1;i<=4;i++)
                        m.Box(0,i*.245f,-.36f+i*.069f,.51f,.046f,.12f,Teal);
                    m.Box(0,1.23f,0,.56f,.06f,.19f,Teal);
                    break;
                case BookStand:
                    foreach(int x in signs) m.Box(x*.39f,0,0,.052f,.98f,.34f,Timber);
                    for(int row=0;row<2;row++)
                    {
                        float y=.09f+row*.46f;
                        m.Box(0,y,0,.80f,.045f,.34f,Wood);
                        for(int i=0;i<6;i++) m.Box(-.30f+i*.105f,y+.045f,-.015f,.084f,
                            .23f+(i%3)*.045f,.22f,new[]{Clay,Sage,Blue,Cream}[i%4]);
                    }
                    break;
                case RoadBarrier:
                    foreach(int x in signs)
                    {
                        m.Box(x*.49f,0,0,.17f,.065f,.47f,Rubber);
                        m.Box(x*.49f,.065f,0,.075f,.79f,.075f,Steel);
                    }
                    for(int i=0;i<7;i++) m.Box((i-3)*.156f,.48f,0,.156f,.22f,.09f,i%2==0 ? Amber : Frame);
                    break;
                case Steamer:
                    for(int i=0;i<3;i++)
                    {
                        Drum(i*.15f,.29f,.30f,.14f,Wood);
                        Drum(i*.15f+.115f,.305f,.305f,.035f,Timber);
                    }
                    Drum(.45f,.30f,.16f,.07f,Wood);
                    Handle(0,.52f,0,.07f,.063f,Timber,.016f);
                    break;
                case TeaKettle:
                    Drum(0,.14f,.23f,.12f,Teal);
                    Drum(.12f,.23f,.19f,.17f,Teal);
                    Drum(.29f,.20f,.12f,.045f,Cream);
                    Drum(.335f,.042f,.042f,.038f,Timber);
                    m.Limb(new Vector3(-.16f,.12f,0),new Vector3(-.34f,.32f,0),.088f,.048f,Teal);
                    Handle(0,.24f,0,.166f,.29f,Timber);
                    break;
                case DialScale:
                    m.Box(0,0,0,.46f,.09f,.39f,Teal);
                    Drum(.09f,.15f,.09f,.25f,Teal);
                    Bar(0,.21f,-.16f,0,.21f,-.19f,.138f,Cream);
                    Bar(0,.21f,-.195f,.061f,.28f,-.195f,.009f,Clay);
                    m.Box(0,.34f,0,.54f,.035f,.40f,Steel);
                    break;
                case WickerBasket:
                    m.OpenVessel(.17f,.28f,.28f,Wood,Timber);
                    for(int i=0;i<16;i++)
                    {
                        float a=i*Mathf.PI/8;
                        Bar(.17f*Mathf.Sin(a),.012f,.17f*Mathf.Cos(a),.28f*Mathf.Sin(a),
                            .273f,.28f*Mathf.Cos(a),.008f,Timber);
                    }
                    Handle(0,.265f,0,.235f,.31f,Timber,.02f);
                    break;
                case CarryLantern:
                    Drum(0,.15f,.15f,.065f,Timber);
                    Drum(.065f,.12f,.23f,.11f,Clay);
                    Drum(.175f,.23f,.23f,.20f,Orange);
                    Drum(.375f,.23f,.13f,.11f,Clay);
                    Drum(.485f,.14f,.14f,.043f,Timber);
                    Handle(0,.528f,0,.09f,.14f,Timber,.014f);
                    break;
                case PickleJar:
                    Drum(0,.17f,.29f,.20f,Timber);
                    Drum(.20f,.29f,.28f,.18f,Timber);
                    Drum(.38f,.28f,.16f,.12f,Timber);
                    Drum(.50f,.18f,.19f,.045f,Clay);
                    Drum(.545f,.20f,.12f,.045f,Clay);
                    m.Box(0,.20f,-.28f,.13f,.14f,.016f,Clay);
                    break;
                case Watermelon:
                    m.Taper(0,0,0,.115f,.225f,.12f,Leaf,20,DarkLeaf);
                    m.Taper(0,.12f,0,.225f,.222f,.095f,Leaf,20,DarkLeaf);
                    m.Taper(0,.215f,0,.222f,.154f,.12f,Leaf,20,DarkLeaf);
                    m.Taper(0,.335f,0,.154f,.032f,.042f,Leaf,20,DarkLeaf);
                    Bar(0,.37f,0,.055f,.415f,0,.012f,Timber);
                    break;
                case UmbrellaStand:
                    Drum(0,.19f,.19f,.05f,Frame);
                    Drum(.05f,.16f,.20f,.38f,Teal);
                    for(int i=-1;i<=1;i++)
                    {
                        float x=i*.10f, z=i%2*.062f, y=.69f+.065f*i;
                        m.Taper(x,.42f,z,.034f,.073f,y-.42f,i==0 ? Clay : Blue,8);
                        Bar(x,y,z,x,y+.13f,z,.014f,Timber);
                        Bar(x,y+.13f,z,x+.041f,y+.13f,z,.017f,Timber);
                    }
                    break;
                case GardenCabbage:
                    Drum(0,.085f,.16f,.14f,Cream);
                    for (int i=0;i<8;i++)
                    {
                        float a=i*Mathf.PI/4;
                        var tip=new Vector3(Mathf.Sin(a)*.20f,.27f+i%2*.06f,Mathf.Cos(a)*.20f);
                        m.Limb(Vector3.up*.065f,tip,.055f,.11f,i%2==0 ? Leaf : Lime,6);
                        m.Limb(tip,tip+Vector3.up*.12f,.11f,.025f,Leaf,6);
                    }
                    Drum(.13f,.13f,.075f,.22f,Lime);
                    break;
                case Persimmon:
                    Drum(0,.045f,.17f,.09f,Clay);
                    Drum(.09f,.17f,.17f,.09f,Orange);
                    Drum(.18f,.17f,.075f,.075f,Orange);
                    Drum(.255f,.082f,.025f,.025f,DarkLeaf);
                    Bar(0,.27f,0,.025f,.35f,0,.016f,Timber);
                    break;
                case PlankDoor:
                    m.Box(0,0,0,1.02f,2.05f,.085f,Timber);
                    for (int j=0;j<5;j++)
                        m.Box((j-2)*.191f,.045f,-.045f,.182f,1.96f,.025f,Wood);
                    foreach (float h in new[]{.28f,1.63f})
                        m.Box(0,h,-.062f,.98f,.095f,.025f,Timber);
                    m.Box(.35f,.89f,-.085f,.075f,.15f,.06f,Steel);
                    break;
                case LatticeWindow:
                    m.Box(0,0,0,1.12f,.94f,.095f,Frame);
                    m.Box(0,.065f,-.055f,.98f,.81f,.025f,Glass);
                    foreach (float x in new[]{-.25f,0,.25f})
                        m.Box(x,.065f,-.072f,.045f,.81f,.025f,Wood);
                    m.Box(0,.45f,-.076f,1,.048f,.028f,Wood);
                    break;
                case FestoonLantern:
                    Drum(0,.034f,.034f,.12f,Yellow);
                    Drum(.12f,.17f,.36f,.18f,Clay);
                    Drum(.30f,.36f,.34f,.33f,Orange);
                    Drum(.63f,.34f,.13f,.18f,Amber);
                    Drum(.81f,.03f,.03f,.03f,Timber);
                    break;
                case KilnBrick:
                    m.Box(0,0,0,.72f,.23f,1.03f,Brick);
                    break;
                case Firewood:
                    m.Limb(new(0,.16f,-1.3f),new(0,.16f,1.3f),.16f,.145f,Wood,8);
                    break;
                default: throw new System.ArgumentOutOfRangeException(nameof(kind));
            }
            return m;
        }
    }
}
