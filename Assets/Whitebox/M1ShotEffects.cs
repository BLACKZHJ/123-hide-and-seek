using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HideAndSeek
{
    public sealed partial class M1View
    {
        Material tracerPaint, flashPaint, markPaint;
        Transform shotEffects, tracer;
        readonly List<GameObject> marks = new();
        float launchedAt, visibleDistance;
        bool landed;
        AudioClip impactCue;

        Material Paint(Color color, float emission)
        {
            var mat = new Material(hunterMaterial);
            mat.color = color;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor",color * emission);
            return mat;
        }

        Transform Piece(PrimitiveType shape, Material paint, string label, Vector3 position, Vector3 size)
        {
            var obj=GameObject.CreatePrimitive(shape);
            obj.name=label;
            obj.layer=2;
            obj.GetComponent<Collider>().enabled=false;
            var renderer=obj.GetComponent<Renderer>();
            renderer.sharedMaterial=paint;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            obj.transform.SetParent(shotEffects,false);
            obj.transform.position=position;
            obj.transform.localScale=size;
            return obj.transform;
        }

        void ClearShotEffects()
        {
            if (shotEffects) { Destroy(shotEffects.gameObject); shotEffects=null; }
            foreach (var mark in marks) if (mark) Destroy(mark);
            marks.Clear();
            tracer=null;
            landed=true;
        }

        void UpdateShotEffects(M1GameState game)
        {
            var b=game.bullet.Value;
            bool launched=b.stage!=BulletStage.None && lastShotSerial!=game.shotSerial.Value;
            if (launched)
            {
                if (!tracerPaint)
                {
                    tracerPaint=Paint(new Color(1,.71f,.20f),1.5f);
                    flashPaint=Paint(new Color(1,.91f,.67f),2);
                    markPaint=Paint(new Color(.12f,.085f,.06f),0);
                    impactCue=Tone("Impact",108,.16f);
                }
                if (!shotEffects) shotEffects=new GameObject("Shot effects").transform;
                if (tracer) Destroy(tracer.gameObject);
                lastShotSerial=game.shotSerial.Value;
                launchedAt=Time.unscaledTime;
                landed=false;
                visibleDistance=0;
                tracer=Piece(PrimitiveType.Sphere,tracerPaint,"Tracer",b.origin,Vector3.one*.04f);
                tracer.rotation=Quaternion.LookRotation(b.direction);
                var flash=Piece(PrimitiveType.Sphere,flashPaint,"Flash",b.origin,new Vector3(.085f,.085f,.16f));
                flash.rotation=tracer.rotation;
                Destroy(flash.gameObject,.045f);
                Sound(shotCue,b.origin,true);
            }

            if (hand && hand.activeSelf)
            {
                float kick=game.shotSerial.Value==0 ? 0 : Mathf.Clamp01(1-(Time.unscaledTime-launchedAt)/.15f);
                float lower = Mathf.SmoothStep(0,1,radarRaise);
                hand.transform.localPosition=new Vector3(.15f+.055f*lower,
                    -.095f+.018f*kick-.22f*lower,.39f-.055f*kick-.04f*lower);
                hand.transform.localRotation=Quaternion.Euler(-5-9*kick+38*lower,-10+10*lower,9*lower);
            }
            if (!tracer) return;
            if (b.stage==BulletStage.None)
            {
                Destroy(tracer.gameObject);
                return;
            }
            float end=Vector3.Distance(b.origin,b.position);
            visibleDistance=Mathf.MoveTowards(visibleDistance,end,M1GameState.BulletSpeed*Time.unscaledDeltaTime);
            float tail=Mathf.Min(visibleDistance,2.6f);
            tracer.position=b.origin+b.direction*(visibleDistance-tail*.5f);
            float width=.035f+visibleDistance*.0016f;
            tracer.localScale=new Vector3(width,width,Mathf.Max(.06f,tail));
            if (b.stage==BulletStage.Flying || visibleDistance<end-.01f || Time.unscaledTime-launchedAt<.035f) return;
            Destroy(tracer.gameObject);
            if (landed || b.stage==BulletStage.Miss) return;
            landed=true;
            fireFeedbackUntil=Time.unscaledTime+.45f;
            var parent=game.PropTransform(b.prop);
            var point=parent ? parent.TransformPoint(b.localPoint) : b.position;
            var normal=parent ? parent.TransformDirection(b.localNormal) : b.normal;
            if (b.stage != BulletStage.Capture)
            {
                var mark=Piece(PrimitiveType.Sphere,markPaint,"Impact mark",point+normal*.004f,new Vector3(.14f,.14f,.018f));
                mark.rotation=Quaternion.LookRotation(normal);
                if (parent) mark.SetParent(parent,true);
                marks.RemoveAll(obj=>!obj);
                marks.Add(mark.gameObject);
                Destroy(mark.gameObject,5);
            }
            Sound(impactCue,point,true);
            StartCoroutine(Scatter(point,normal));
        }

        IEnumerator Scatter(Vector3 point,Vector3 normal)
        {
            const int count=6;
            var chips=new Transform[count];
            var speeds=new Vector3[count];
            var basis=Quaternion.FromToRotation(Vector3.up,normal);
            for (int i=0;i<count;i++)
            {
                chips[i]=Piece(PrimitiveType.Cube,tracerPaint,"Impact fleck",point+normal*.02f,Vector3.one*.038f);
                float angle=2*Mathf.PI*i/count;
                speeds[i]=basis*new Vector3(Mathf.Cos(angle)*1.2f,1.4f+i*.18f,Mathf.Sin(angle)*1.2f);
            }
            for (float t=0;t<.28f;t+=Time.deltaTime)
            {
                for (int i=0;i<count;i++)
                {
                    if (!chips[i]) yield break;
                    speeds[i]+=Physics.gravity*Time.deltaTime;
                    chips[i].position+=speeds[i]*Time.deltaTime;
                    chips[i].localScale=Vector3.one*(.038f*(1-t/.28f));
                }
                yield return null;
            }
            foreach (var chip in chips) if (chip) Destroy(chip.gameObject);
        }

        void OnDestroy()
        {
            ClearShotEffects();
            ClearGear();
            DestroyRadio();
            if (sweepMaterial) Destroy(sweepMaterial);
            if (echoTriangle) Destroy(echoTriangle);
            if (echoSendCue) Destroy(echoSendCue);
            if (echoHitCue) Destroy(echoHitCue);
            if (echoMissCue) Destroy(echoMissCue);
            if (tracerPaint) Destroy(tracerPaint);
            if (flashPaint) Destroy(flashPaint);
            if (markPaint) Destroy(markPaint);
        }
    }
}
