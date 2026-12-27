using UnityEngine;
using System.Linq;
public sealed class R33Effects:MonoBehaviour
{
 R33Drive car;
 ParticleSystem sparks,powder;
 Light flame;
 LineRenderer[] plumes;
 float hitTime,fragmentAt;
 uint resetSeen;
 ParticleSystem fragments;
 void Start(){
  car=GetComponent<R33Drive>();if(car.ai){enabled=false;return;}
  gameObject.AddComponent<RidgeAirflow>();
  CreateSparks();
  var pipe=GetComponentsInChildren<Transform>().FirstOrDefault(x=>x.name=="Exhaust");
  if(!pipe){enabled=false;return;}
  var obj=new GameObject("Exhaust glow");obj.transform.SetParent(transform,false);
  var p=transform.InverseTransformPoint(pipe.position);p.z=-2.44f;obj.transform.localPosition=p;
  flame=obj.AddComponent<Light>();flame.range=1.55f;flame.color=new Color(.12f,.48f,1);flame.intensity=0;
  plumes=new LineRenderer[4];
  for(int i=0;i<4;i++){
   var plume=plumes[i]=new GameObject("Boost jet").AddComponent<LineRenderer>();plume.transform.SetParent(transform,false);
   plume.sharedMaterial=car.smokeMat;plume.useWorldSpace=false;plume.positionCount=2;
   plume.startWidth=i<2?.114f:.069f;plume.endWidth=.002f;
   plume.startColor=i<2?new Color(.1f,.52f,1,.92f):Color.white;plume.endColor=new Color(.16f,.25f,1,.02f);
   plume.SetPosition(0,new Vector3(p.x+(i%2==0?.05f:-.05f),.192f,-2.32f));plume.enabled=false;
  }

 }
 void LateUpdate(){
  if(resetSeen!=car.resetVersion){
      resetSeen=car.resetVersion;
      hitTime=fragmentAt=0;
      if(sparks)sparks.Clear();
      if(fragments)fragments.Clear();
      if(powder)powder.Clear();
  }
  if(!flame)return;
  float pulse=.76f+.24f*Mathf.Sin(Time.time*83);
  float power=car.physicalBoost*(1+.7f*car.boostPunch);
  pulse*=power;
  flame.intensity=pulse*3;
  for(int i=0;i<4;i++){var plume=plumes[i];plume.enabled=power>.01f;
   if(plume.enabled)plume.SetPosition(1,plume.GetPosition(0)-Vector3.forward*(i<2?.91f:.52f)*pulse);}
 }
 void CreateSparks()
 {
     sparks = new GameObject("Rail filings").AddComponent<ParticleSystem>();
     sparks.transform.SetParent(transform, false);
     sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
     var main = sparks.main;
     main.maxParticles = 180;
     main.gravityModifier = 1.15f;
     main.simulationSpace = ParticleSystemSimulationSpace.World;
     main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
     var emission = sparks.emission;
     emission.enabled = false;
     var cooling = sparks.colorOverLifetime;
     cooling.enabled = true;
     var gradient = new Gradient();
     gradient.SetKeys(new[] {
         new GradientColorKey(new Color(1,.87f,.55f), 0),
         new GradientColorKey(new Color(1,.45f,.07f), .24f),
         new GradientColorKey(new Color(.85f,.085f,.009f), .8f)
     }, new[] {
         new GradientAlphaKey(1,0), new GradientAlphaKey(.8f,.3f), new GradientAlphaKey(0,1)
     });
     cooling.color = gradient;
     var collision = sparks.collision;
     collision.enabled = true;
     collision.type = ParticleSystemCollisionType.World;
     collision.quality = ParticleSystemCollisionQuality.Medium;
     collision.bounce = .31f;
     collision.dampen = .48f;
     collision.lifetimeLoss = .42f;
     collision.radiusScale = .4f;
     var renderer = sparks.GetComponent<ParticleSystemRenderer>();
     renderer.sharedMaterial = Resources.Load<Material>("RidgeFX/HotSteel");
     renderer.renderMode = ParticleSystemRenderMode.Stretch;
     renderer.velocityScale = .013f;
     renderer.lengthScale = 1.45f;
     renderer.minParticleSize = .0016f;
     sparks.Play();
     powder=Instantiate(sparks,transform);
     powder.name="Shoulder powder";
     var snow=powder.colorOverLifetime;snow.enabled=false;
     var soft=powder.collision;soft.enabled=false;
     var flakes=powder.GetComponent<ParticleSystemRenderer>();
     flakes.sharedMaterial=car.smokeMat;flakes.renderMode=ParticleSystemRenderMode.Billboard;
     powder.Play();
     fragments=Instantiate(sparks,transform);
     fragments.name="Guardrail chips";
     var bits=fragments.main;
     bits.maxParticles=36;bits.gravityModifier=1.5f;
     var tint=fragments.colorOverLifetime;tint.enabled=false;
     var chips=fragments.GetComponent<ParticleSystemRenderer>();
     chips.renderMode=ParticleSystemRenderMode.Billboard;
     chips.sharedMaterial=car.smokeMat;
     fragments.Play();
 }

 void OnCollisionEnter(Collision hit) => Scrape(hit,true);
 void OnCollisionStay(Collision hit) => Scrape(hit,false);

 void Scrape(Collision hit, bool first)
 {
     if (!sparks || hit.contactCount == 0 || Time.time < hitTime) return;
     bool bank=R33Drive.SoftBank(hit.collider,transform.position.y);
     if (!bank && !hit.collider.name.StartsWith("Continuous guard", System.StringComparison.Ordinal)) return;
     var contact = hit.GetContact(0);
     if (Mathf.Abs(contact.normal.y) > .55f) return;
     var tangent = Vector3.ProjectOnPlane(car.rb.GetPointVelocity(contact.point), contact.normal);
     float slide = tangent.magnitude;
     float strike = first ? Mathf.Abs(Vector3.Dot(hit.relativeVelocity,contact.normal)) : 0;
     if(first && !bank && strike>7 && Time.time>=fragmentAt){
         fragmentAt=Time.time+.24f;
         int chips=Mathf.Clamp(Mathf.RoundToInt(strike*.72f),4,16);
         for(int k=0;k<chips;k++){
             var chip=new ParticleSystem.EmitParams{
                 position=contact.point+contact.normal*.07f,
                 velocity=contact.normal*Random.Range(1,4f)+Vector3.up*Random.Range(.35f,2.9f)+tangent*.12f,
                 startColor=k%2==0?new Color(.15f,.14f,.13f,.84f):new Color(.62f,.64f,.66f,.78f),
                 startSize=Random.Range(.035f,.093f),startLifetime=Random.Range(.2f,.64f)
             };
             fragments.Emit(chip,1);
         }
     }
     float energy = Mathf.Clamp01((slide - 4) / 42 + strike / 13);
     if (energy < .075f) return;
     hitTime = Time.time + Random.Range(.022f,.055f);
     int amount = Mathf.CeilToInt(energy * Random.Range(5f,12f)) + (first ? Mathf.Min(18,Mathf.RoundToInt(strike*2)) : 0);
     for (int i=0; i<amount; i++)
     {
         var point = hit.GetContact(i % hit.contactCount);
         if (Mathf.Abs(point.normal.y) > .55f) continue;
         // Filings retain some forward velocity while falling behind the chassis.
         float scatter = Random.Range(.45f,1.3f) * energy;
         var velocity = tangent * Random.Range(.08f,.48f)
             + point.normal * (.4f + scatter * 3.6f)
             + Vector3.up * Random.Range(-1.8f,4.4f) * scatter;
         var particle = new ParticleSystem.EmitParams {
             position = point.point + point.normal * .045f,
             velocity = velocity,
             startSize = Random.Range(.012f,.036f),
             startLifetime = Random.Range(.09f,.38f) * (.6f + .5f * energy)
         };
         if(bank){
             particle.startColor=new Color(.86f,.92f,1,.58f);
             particle.startSize=Random.Range(.1f,.33f);particle.startLifetime=.42f;
             powder.Emit(particle,1);
         }else sparks.Emit(particle,1);
     }
 }
}

