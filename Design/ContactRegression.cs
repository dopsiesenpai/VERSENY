var race=Object.FindAnyObjectByType<R33Race>();
var c=race.car;
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
object Read(string key)=>typeof(R33Drive).GetField(key,flags).GetValue(c);
var log=new System.Collections.Generic.List<string>();
int failures=0;
void Check(bool ok,string label){if(!ok)failures++;log.Add((ok?"PASS ":"FAIL ")+label);}
if(GameConfig.Online || c.ai || !c.enabled) throw new System.InvalidOperationException("Use a disposable solo session.");
var front=(AudioSource)Read("frontTyres");var loops=(AudioSource[])Read("loop");
while(Time.timeSinceLevelLoad<4)await Awaitable.NextFrameAsync();
try{
foreach(float side in new[]{-1f,1f})foreach(float into in new[]{2.6f,14f}){
 c.Respawn(0,0,side*6.04f);await Awaitable.WaitForSecondsAsync(.62f);
 c.rb.linearVelocity=c.rb.rotation*new Vector3(side*into,0,24);
 float max=0,pan=0,cut=0;int scrapes=0;
 for(int i=0;i<24;i++){
 await Awaitable.FixedUpdateAsync();
 if((float)Read("scrapeUntil")>Time.time)scrapes++;
 cut=Mathf.Max(cut,(float)Read("driveRecovery"));
 if(c.impact>max){max=c.impact;pan=(float)Read("sideHit");}
 }
 int count=(int)Read("barrierStrikes");
 float penalty=(float)Read("lastRailLoss");
 Check(into<3?count==0 && penalty==0 && scrapes>0:count==1 && penalty>0 && penalty<=24*c.maximumRailLoss && pan*side>.8f && cut>0,"rail response");
 log.Add($"side={side} normal={into} impact={max:F2} pan={pan:F2} strikes={Read("barrierStrikes")} penalty={Read("lastRailLoss")} torqueDip={cut:F2} scrapeSteps={scrapes} speed={c.speed:F1}");
}
c.Respawn(0);await Awaitable.WaitForSecondsAsync(.8f);
c.rb.linearVelocity=c.rb.rotation*Vector3.forward*29;
await Awaitable.WaitForSecondsAsync(.35f);
Check(front.volume<.01f && loops[6].volume<.01f,"quiet straight");
log.Add($"straight front={front.volume:F3} rear={loops[6].volume:F3}");
c.rb.linearVelocity=c.rb.rotation*new Vector3(6,0,29);
await Awaitable.WaitForSecondsAsync(.16f);
log.Add($"slip front={front.volume:F3} rear={loops[6].volume:F3} pitches={front.pitch:F2}/{loops[6].pitch:F2} playing={front.isPlaying}/{loops[6].isPlaying}");
Check(front.volume>.05f && loops[6].volume>.05f && front.pitch>loops[6].pitch && front.isPlaying && loops[6].isPlaying,"front/rear slip cues");
log.Add($"Failures {failures}");return log.ToArray();
}finally{c.Respawn(0);}



