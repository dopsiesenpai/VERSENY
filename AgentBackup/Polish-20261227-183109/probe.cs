var race=Object.FindAnyObjectByType<R33Race>(); var c=race.car;
var log=new System.Text.StringBuilder("sample,time,frameMs,kph,grounded,slip,drift,gear,charge,voices\n");
var frames=new System.Collections.Generic.List<float>();
var sources=Object.FindObjectsByType<AudioSource>();
int snow=System.Array.FindIndex(c.route.Center,p=>p.y>200);
foreach(int index in new[]{0,Mathf.Max(1,snow)})foreach(int target in new[]{60,100,150,200}){
c.Respawn(index); await Awaitable.WaitForSecondsAsync(.55f);
c.rb.linearVelocity=c.rb.rotation*Vector3.forward*(target/3.6f);
float t=Time.time;
for(int j=0;j<30;j++){await Awaitable.NextFrameAsync();
int voices=0;foreach(var s in sources)if(s&&s.isPlaying)voices++;
frames.Add(Time.unscaledDeltaTime*1000);
log.AppendLine($"{index}-{target},{Time.time-t:F3},{Time.unscaledDeltaTime*1000:F2},{c.speed:F2},{c.grounded},{c.slip:F2},{c.drift:F3},{c.gear},{c.charge},{voices}");
if(j==14)ScreenCapture.CaptureScreenshot($"AgentBackup/Polish-20261227-183109/verified-{index}-{target}.png");}}
System.IO.File.WriteAllText("AgentBackup/Polish-20261227-183109/verified.csv",log.ToString());frames.Sort();return new{snow,median=frames[frames.Count/2],p95=frames[(int)(frames.Count*.95f)]};
