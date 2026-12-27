using UnityEngine;
public sealed class R33Effects:MonoBehaviour
{
 R33Drive car;
 ParticleSystem sparks,powder;
 float hitTime,fragmentAt;
 uint resetSeen;
 ParticleSystem fragments;
 void Start(){
  car=GetComponent<R33Drive>();if(car.ai){enabled=false;return;}
  CreateSparks();

 }
 void LateUpdate(){
  if(resetSeen!=car.resetVersion){
      resetSeen=car.resetVersion;
      hitTime=fragmentAt=0;
      if(sparks)sparks.Clear();
      if(fragments)fragments.Clear();
      if(powder)powder.Clear();
  }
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

