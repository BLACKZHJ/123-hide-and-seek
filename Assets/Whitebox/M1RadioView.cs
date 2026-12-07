using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HideAndSeek
{
    public sealed partial class M1View
    {
        const int DialSize = 192;
        const int RadioLayer = 30;
        const float DialCenter = (DialSize - 1) * .5f, RingPixels = 25;
        readonly List<Material> radioPaints = new();
        Transform radioMount, radioThumb, radioSwitch;
        Camera radioCamera;
        UniversalAdditionalCameraData worldCameraData;
        int savedRadioLayerMask;
        Texture2D radioDisplay;
        Color32[] dialFace, dialFrame;
        float nextDialFrame;
        bool dialActive;
        static readonly Color32 SweepGreen = new(108, 236, 173, 255);
        static readonly Color32 BlipRed = new(255, 60, 57, 255);
        static readonly Color32 DisplayCream = new(248, 248, 212, 255);

        Material RadioPaint(Color color)
        {
            var material = Paint(color,.32f);
            radioPaints.Add(material);
            return material;
        }

        static Transform AddRadioPart(Transform parent, int layer, string label, PrimitiveType shape,
            Material material, Vector3 position, Vector3 size)
        {
            var obj = GameObject.CreatePrimitive(shape);
            obj.name = label;
            obj.layer = layer;
            var collider = obj.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            obj.transform.SetParent(parent,false);
            obj.transform.localPosition = position;
            obj.transform.localScale = size;
            var renderer = obj.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return obj.transform;
        }

        Transform RadioPart(string label, PrimitiveType shape, Material material, Vector3 position, Vector3 size) =>
            AddRadioPart(radioMount,RadioLayer,label,shape,material,position,size);

        Transform MakeRemoteRadio()
        {
            var mount = new GameObject("Officer patrol radio").transform;
            mount.SetParent(transform,false);
            var green = RadioPaint(new Color(.10f,.25f,.20f));
            var black = RadioPaint(new Color(.045f,.073f,.066f));
            var glass = RadioPaint(new Color(.30f,.49f,.37f));
            AddRadioPart(mount,2,"Radio case",PrimitiveType.Cube,green,Vector3.zero,new(.105f,.167f,.060f));
            AddRadioPart(mount,2,"Antenna",PrimitiveType.Cylinder,black,new(-.032f,.12f,0),new(.014f,.042f,.014f));
            AddRadioPart(mount,2,"Display",PrimitiveType.Cube,glass,new(0,-.008f,-.031f),new(.084f,.077f,.004f));
            AddRadioPart(mount,2,"Speaker",PrimitiveType.Cube,black,new(0,.052f,-.031f),new(.068f,.022f,.004f));
            return mount;
        }

        void MakeRadio()
        {
            radioMount = new GameObject("Officer left hand radio").transform;
            radioMount.SetParent(eye.transform,false);
            // URP clears depth between the street and this camera, preserving the case's own occlusion.
            radioCamera = new GameObject("Held radio camera").AddComponent<Camera>();
            radioCamera.transform.SetParent(eye.transform,false);
            radioCamera.CopyFrom(eye);
            radioCamera.cullingMask = 1 << RadioLayer;
            radioCamera.farClipPlane = 1f;
            radioCamera.useOcclusionCulling = false;
            var overlay = radioCamera.GetUniversalAdditionalCameraData();
            overlay.renderType = CameraRenderType.Overlay;
            overlay.renderPostProcessing = false;
            overlay.renderShadows = false;
            overlay.requiresColorOption = overlay.requiresDepthOption = CameraOverrideOption.Off;
            worldCameraData = eye.GetUniversalAdditionalCameraData();
            savedRadioLayerMask = eye.cullingMask & (1 << RadioLayer);
            eye.cullingMask &= ~(1 << RadioLayer);
            worldCameraData.cameraStack.Add(radioCamera);
            var green = RadioPaint(new Color(.10f,.25f,.20f));
            var trim = RadioPaint(new Color(.17f,.32f,.26f));
            var black = RadioPaint(new Color(.045f,.073f,.066f));
            var brass = RadioPaint(new Color(.82f,.64f,.34f));
            var skin = RadioPaint(new Color(.69f,.48f,.34f));
            var navy = RadioPaint(new Color(.17f,.23f,.30f));

            Transform Box(string label, Material paint, Vector3 at, Vector3 size) =>
                RadioPart(label,PrimitiveType.Cube,paint,at,size);
            void Oval(string label, Material paint, Vector3 at, Vector3 size) =>
                RadioPart(label,PrimitiveType.Sphere,paint,at,size);
            Box("Rubber housing",black,new(0,0,.004f),new(.136f,.202f,.05f));
            Box("Enamel face",green,new(0,0,-.012f),new(.128f,.195f,.035f));
            Box("Bottom bumper",black,new(0,-.093f,-.003f),new(.139f,.019f,.058f));
            Box("Side rail",trim,new(-.067f,0,0),new(.008f,.17f,.054f));
            Box("Side rail",trim,new(.067f,0,0),new(.008f,.17f,.054f));
            Box("Antenna socket",brass,new(-.043f,.105f,.002f),new(.026f,.012f,.028f));
            var antenna = RadioPart("Rubber antenna",PrimitiveType.Cylinder,black,
                new(-.043f,.147f,.002f),new(.017f,.037f,.017f));
            antenna.localRotation = Quaternion.Euler(0,0,4);
            RadioPart("Channel knob",PrimitiveType.Cylinder,black,new(.043f,.11f,.002f),new(.027f,.012f,.027f));
            Box("Knob index",brass,new(.043f,.123f,0),new(.004f,.003f,.014f));
            for (int i=0;i<4;i++)
                Box("Speaker slot",black,new(0,.084f-i*.007f,-.031f),new(.079f-i*.003f,.0035f,.003f));
            Box("Screen bezel",black,new(0,-.006f,-.032f),new(.118f,.119f,.009f));
            radioDisplay = new Texture2D(DialSize,DialSize,TextureFormat.RGBA32,false)
                { name = "Patrol radar LCD", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            BuildDialFace();
            var screen = new Material(Resources.Load<Shader>("PatrolRadioLCD"));
            screen.SetTexture("_MainTex",radioDisplay);
            radioPaints.Add(screen);
            RadioPart("Radar display",PrimitiveType.Quad,screen,new(0,-.006f,-.040f),new(.111f,.111f,1));
            Box("Switch recess",black,new(-.029f,-.077f,-.029f),new(.041f,.019f,.012f));
            radioSwitch = Box("Transmit switch",brass,new(-.029f,-.075f,-.038f),new(.032f,.012f,.006f));
            for (int i=0;i<3;i++)
                Box("Lower vent",black,new(.016f+i*.009f,-.077f,-.031f),new(.004f,.012f,.003f));

            // The hand cups the case from below. Thumb and transmit switch depress together.
            var sleeve = RadioPart("Left uniform sleeve",PrimitiveType.Cube,navy,
                new(-.084f,-.148f,.006f),new(.094f,.145f,.070f));
            sleeve.localRotation = Quaternion.Euler(-17,5,-28);
            Oval("Left palm",skin,new(-.061f,-.075f,.004f),new(.077f,.11f,.062f));
            for (int i=0;i<3;i++)
                Oval("Fingertip",skin,new(.066f,-.027f-i*.016f,-.004f),new(.025f,.019f,.047f));
            radioThumb = RadioPart("Left thumb",PrimitiveType.Sphere,skin,new(-.060f,-.069f,-.041f),
                new(.073f,.023f,.023f));
        }

        void BuildDialFace()
        {
            dialFace = new Color32[DialSize * DialSize];
            dialFrame = new Color32[dialFace.Length];
            var face = new Color(.048f,.14f,.12f);
            var grid = new Color(.32f,.54f,.41f);
            for (int y=0;y<DialSize;y++)
            for (int x=0;x<DialSize;x++)
            {
                float dx=x-DialCenter, dy=y-DialCenter;
                float r=Mathf.Sqrt(dx*dx+dy*dy);
                float tick=Mathf.Abs(Mathf.Repeat(Mathf.Atan2(dx,dy)*Mathf.Rad2Deg+7.5f,15)-7.5f);
                float rings=Mathf.Min(Mathf.Abs(r-RingPixels),Mathf.Abs(r-2*RingPixels),Mathf.Abs(r-3*RingPixels));
                float lines=Mathf.Clamp01(1.6f-rings);
                if (r<3*RingPixels)
                    lines=Mathf.Max(lines, .38f*Mathf.Clamp01(1.3f-Mathf.Min(Mathf.Abs(dx),Mathf.Abs(dy))));
                if (r>78 && r<83 && tick<.9f) lines=.8f;
                var color=Color.Lerp(face,grid,lines);
                if (r>85) color=new Color(.035f,.095f,.083f);
                if (dy>79 && dy<88 && Mathf.Abs(dx)<(88-dy)*.58f) color=DisplayCream;
                dialFace[y*DialSize+x]=color;
            }
            PaintDial(float.PositiveInfinity);
        }

        void Spot(float cx,float cy,float radius,Color32 color,float opacity)
        {
            int radiusPixels=Mathf.CeilToInt(radius+1);
            int midX=Mathf.RoundToInt(cx),midY=Mathf.RoundToInt(cy);
            for (int y=Mathf.Max(0,midY-radiusPixels);y<=Mathf.Min(DialSize-1,midY+radiusPixels);y++)
            for (int x=Mathf.Max(0,midX-radiusPixels);x<=Mathf.Min(DialSize-1,midX+radiusPixels);x++)
            {
                float dx=x-cx,dy=y-cy;
                float edge=Mathf.Clamp01(radius+.6f-Mathf.Sqrt(dx*dx+dy*dy))*opacity;
                if (edge>0) dialFrame[y*DialSize+x]=Color32.Lerp(dialFrame[y*DialSize+x],color,edge);
            }
        }

        void PaintDial(float elapsed)
        {
            System.Array.Copy(dialFace,dialFrame,dialFace.Length);
            float sweepRadius=(elapsed-CenterCrossing)*RingPixels/RingInterval;
            if (sweepRadius>=0 && sweepRadius<87)
            {
                // Stamp only the moving circumference instead of repainting the whole dial per scan step.
                int samples=Mathf.Max(12,Mathf.CeilToInt(sweepRadius*5));
                for (int i=0;i<samples;i++)
                {
                    float angle=2*Mathf.PI*i/samples;
                    Spot(DialCenter+sweepRadius*Mathf.Sin(angle),DialCenter+sweepRadius*Mathf.Cos(angle),
                        1.6f,SweepGreen,.85f);
                }
            }
            float strength = Mathf.Clamp01((DisplayDuration-elapsed)/.42f);
            if (strength>0)
            {
                for (int ring=1;ring<=3;ring++)
                {
                    if (elapsed<CenterCrossing+ring*RingInterval) break;
                    for (int sector=0;sector<8;sector++)
                    {
                        if ((radarContacts & M1GameState.RadarContactBit((RadarRing)ring,sector))==0) continue;
                        float angle=(sector*45f-yaw)*Mathf.Deg2Rad;
                        float x=DialCenter+ring*RingPixels*Mathf.Sin(angle);
                        float y=DialCenter+ring*RingPixels*Mathf.Cos(angle);
                        Spot(x,y,7.5f,new Color32(108,32,32,255),strength);
                        Spot(x,y,5.8f,BlipRed,strength);
                    }
                }
            }
            bool center = strength>0 && elapsed>=CenterCrossing && (radarContacts&1u)!=0;
            if (center) Spot(DialCenter,DialCenter,9,BlipRed,strength);
            // Outline stays visible over the red center contact.
            void ArrowEdge(Vector2 a,Vector2 b)
            {
                for (int i=0;i<=16;i++)
                {
                    Vector2 p=Vector2.Lerp(a,b,i/16f);
                    Spot(DialCenter+p.x,DialCenter+p.y,1.15f,DisplayCream,1);
                }
            }
            Vector2 tip=new(0,10),left=new(-7,-7),notch=new(0,-4),right=new(7,-7);
            ArrowEdge(tip,left); ArrowEdge(left,notch); ArrowEdge(notch,right); ArrowEdge(right,tip);
            if (radarContacts==0 && strength>0 && elapsed>=CenterCrossing+3*RingInterval)
            {
                // A neutral dash at the foot of the screen acknowledges a completed empty sweep.
                for (int y=7;y<10;y++) for(int x=87;x<105;x++)
                    dialFrame[y*DialSize+x]=Color32.Lerp(dialFrame[y*DialSize+x],DisplayCream,strength);
            }
            radioDisplay.SetPixels32(dialFrame);
            radioDisplay.Apply(false,false);
        }

        void UpdateRadio(float elapsed)
        {
            if (radarRaise <= 0 || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            {
                HideRadio();
                return;
            }
            if (!radioMount) MakeRadio();
            radioMount.gameObject.SetActive(true);
            radioCamera.enabled = true;
            radioCamera.fieldOfView = eye.fieldOfView;
            float press=elapsed<.3f ? Mathf.Sin(Mathf.PI*elapsed/.3f) : 0;
            // Anchor to viewport coordinates for narrow windows and different camera aspect ratios.
            const float depth=.34f;
            float halfHeight=depth*Mathf.Tan(eye.fieldOfView*.5f*Mathf.Deg2Rad);
            float raise=Mathf.SmoothStep(0,1,radarRaise);
            float x=-halfHeight*eye.aspect+.058f+.063f*raise;
            radioMount.localScale=Vector3.one*.76f;
            radioMount.localPosition=new Vector3(x,-halfHeight+Mathf.Lerp(-.15f,.117f,raise)+.004f*press,depth);
            radioMount.localRotation=Quaternion.Euler(15-16*raise-1.5f*press,12-8*raise,-16+13*raise);
            radioThumb.localPosition=new Vector3(-.060f+.008f*press,-.069f-.002f*press,-.041f+.003f*press);
            radioThumb.localRotation=Quaternion.Euler(0,0,-17-6*press);
            radioSwitch.localPosition=new Vector3(-.029f,-.075f,-.038f+.003f*press);
            bool active=elapsed<DisplayDuration;
            if ((active && Time.unscaledTime>=nextDialFrame) || dialActive!=active)
            {
                PaintDial(elapsed);
                nextDialFrame=Time.unscaledTime+1f/30;
            }
            dialActive=active;
        }

        void DestroyRadio()
        {
            if (radioCamera)
            {
                if (worldCameraData) worldCameraData.cameraStack.Remove(radioCamera);
                if (eye) eye.cullingMask |= savedRadioLayerMask;
                Destroy(radioCamera.gameObject);
            }
            if (radioMount) Destroy(radioMount.gameObject);
            if (radioDisplay) Destroy(radioDisplay);
            foreach (var material in radioPaints) Destroy(material);
        }

        void HideRadio()
        {
            if (radioMount) radioMount.gameObject.SetActive(false);
            if (radioCamera) radioCamera.enabled = false;
        }
    }
}
