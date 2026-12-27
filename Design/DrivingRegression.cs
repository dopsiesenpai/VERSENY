var race=Object.FindAnyObjectByType<R33Race>();
var c=race.car;
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var press=typeof(R33Drive).GetField("driftRequested",flags);
var step=typeof(R33Drive).GetMethod("FixedUpdate",flags);
var toggle=typeof(R33Drive).GetMethod("ToggleBoost",flags);
var log=new System.Collections.Generic.List<string>();
if(GameConfig.Online || c.ai || !c.enabled) throw new System.InvalidOperationException("Run only in a fresh solo race.");
while(Time.timeSinceLevelLoad<4) await Awaitable.NextFrameAsync();
int failures=0;
void Check(bool ok,string name){if(!ok)failures++;log.Add((ok?"PASS ":"FAIL ")+name);}
float oldCharge=c.charge;
try{
c.Respawn(0);await Awaitable.WaitForSecondsAsync(.6f);
foreach(var v in new[]{Vector3.zero,Vector3.forward*10,Vector3.forward*28,Vector3.forward*50,Vector3.back*10,Vector3.right*10,Vector3.up*6}){
c.rb.linearVelocity=c.rb.rotation*v;
await Awaitable.FixedUpdateAsync();
Check(Mathf.Abs(c.speed-3.6f*new Vector2(v.x,v.z).magnitude)<.05f && c.reverse==(v.z<0),"speed "+v+" -> "+c.speed);}
c.traceEnabled=true;
foreach(var i in new[]{0,801}){
float largest=0, maxSlip=0,minAngle=180;
int passed=0;
for(int attempt=0;attempt<10;attempt++){
c.Respawn(i);await Awaitable.WaitForSecondsAsync(.52f);
c.enabled=false;
c.rb.linearVelocity=c.rb.rotation*Vector3.forward*26;
float last=0,maxStep=0,peak=0,angle=0;
for(int j=0;j<48;j++){
bool again=attempt==9 && j>=16 && j<20;
c.AIInput(j<12||again?(.45f+.055f*attempt)*(attempt%2==0?1:-1):0,.32f);
press.SetValue(c,j<12||again);step.Invoke(c,null);
if(j>=12&&!again)maxStep=Mathf.Max(maxStep,Mathf.Abs(last-c.drift));
last=c.drift;peak=Mathf.Max(peak,c.drift);angle=Mathf.Max(angle,Mathf.Abs(c.slip));
await Awaitable.FixedUpdateAsync();}
largest=Mathf.Max(maxStep,largest);maxSlip=Mathf.Max(angle,maxSlip);minAngle=Mathf.Min(minAngle,angle);
if(peak>.95f && maxStep<.09f && last<.001f)passed++;
c.enabled=true;}
Check(passed==10,$"section {i} exits {passed}/10 peak recovery step {largest} angle range {minAngle} to {maxSlip}");}
c.ExportTrace();c.traceEnabled=false;
c.Respawn(0);await Awaitable.WaitForSecondsAsync(.6f);
c.charge=1;
toggle.Invoke(c,null);
for(int i=0;i<25;i++)await Awaitable.FixedUpdateAsync();
Check(c.boosting && Mathf.Abs(c.charge-.875f)<.01f,"boost drain "+c.charge);
toggle.Invoke(c,null);await Awaitable.FixedUpdateAsync();
Check(!c.boosting,"boost cancellation");
c.charge=0;toggle.Invoke(c,null);await Awaitable.FixedUpdateAsync();
Check(!c.boosting,"empty tank");
c.Respawn(0);Check(c.drift==0 && !c.boosting && c.impact==0,"reset");
RacePauseMenu.Active.Toggle();Check(Time.timeScale==0 && AudioListener.pause,"pause");
RacePauseMenu.Active.Resume();Check(Time.timeScale>0 && !AudioListener.pause,"resume");
var fm=Object.FindAnyObjectByType<RaceFinishManager>();
if(fm){
var gates=(RaceCheckpoint[])typeof(RaceFinishManager).GetField("checkpoints",flags).GetValue(fm);
var pass=typeof(RaceFinishManager).GetMethod("PassGate",flags);
var field=typeof(RaceFinishManager).GetField("nextCheckpoint",flags);
if(gates.Length>1){
c.rb.linearVelocity=gates[1].transform.forward*10;pass.Invoke(fm,new object[]{gates[1],c.rb});
Check((int)field.GetValue(fm)==0,"out of order");
c.rb.linearVelocity=gates[0].transform.forward*10;
pass.Invoke(fm,new object[]{gates[0],c.rb});pass.Invoke(fm,new object[]{gates[0],c.rb});
Check((int)field.GetValue(fm)==1,"duplicate gate");}
fm.Restart();Check((int)field.GetValue(fm)==0 && race.clockSeconds==0,"race restart");}
log.Add($"Failures {failures}");return log.ToArray();
}finally{c.enabled=true;c.traceEnabled=false;c.charge=oldCharge;if(RacePauseMenu.IsPaused)RacePauseMenu.Active.Resume();}
