using System;
using System.IO;
using System.Linq;

class RecentEditTests {
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
 static void Main(){
  StickerTests.Run();
  ElementTests.Run();
  string folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
  try{
   using(var dialog=Cptr.CapturePicker(folder)){
    Check(dialog.InitialDirectory==folder&&Directory.Exists(folder),"configured capture folder");
    var extensions=dialog.Filter.Split('|')[1].Split(';');
    Check(extensions.Contains("*.png")&&extensions.Contains("*.mp4")&&
     StickerLibrary.IsPicture("TEST.PNG")&&!StickerLibrary.IsPicture("TEST.MP4"),"mixed file picker");
   }
  }finally{if(Directory.Exists(folder))Directory.Delete(folder);}
  var gesture=new RecentEdit();
  int photos=0,movies=0;
  Check(!gesture.Press(true,0),"before first capture");
  gesture.Saved(100,()=>photos++);
  Check(!gesture.Press(false,6000),"unrelated typing");
  Check(gesture.Press(true,30000)&&gesture.Press(true,30601)&&photos==0,"slow pair");
  Check(gesture.Press(true,31000)&&photos==1,"retry");
  gesture.Press(true,32000);
  gesture.Press(false,32100);
  gesture.Press(true,32200);
  Check(photos==1,"intervening key");
  gesture.Saved(32300,()=>movies++);
  gesture.Press(true,32400);
  Check(movies==0,"pair spans two captures");
  gesture.Press(true,32500);
  Check(movies==1&&photos==1,"newest capture");
  Check(gesture.Press(true,91700)&&gesture.Press(true,92300)&&movies==2,"last 600 ms");
  Check(!gesture.Press(true,92301),"after expiry");
  var plain=new PaintGesture(0,()=>photos++);
  plain.Saved();
  Check(plain.Press(true,200)&&plain.Press(true,400)&&photos==2,"plain P");
  Prefs.FileName=Path.GetTempFileName();
  try{
   var p=new Prefs{CopyEdits=false,Appearance="Classic 95"};
   p.Save();
   var legacy=File.ReadAllLines(Prefs.FileName).Take(11).ToArray();
   File.WriteAllLines(Prefs.FileName,legacy);
   p=Prefs.Load();
   Check(p.Parse()[6]==(69<<8|5)&&!p.CopyEdits&&p.Appearance=="Classic 95","migration");
   File.WriteAllLines(Prefs.FileName,legacy.Concat(new[]{"Shift+Alt+P"}));
   Check(Prefs.Load().Parse()[6]==(69<<8|5),"previous default");
   p.KeysText[6]="Shift+Alt+P";p.Save();
   Check(Prefs.Load().Parse()[6]==(80<<8|5),"explicit P binding");
   p.KeysText[6]="Ctrl+Alt+E";p.Save();
   Check(Prefs.Load().Parse()[6]==(69<<8|3),"custom binding");
   p.KeysText[6]="";p.Save();
   Check(Prefs.Load().Parse()[6]==0,"disabled");
   Check(p.DelaySeconds==3&&p.Parse()[7]==(52<<8|7)&&p.Parse()[8]==(53<<8|7),"delayed defaults");
   p.DelaySeconds=5;p.KeysText[7]="Ctrl+F9";p.KeysText[8]="";p.Save();
   p=Prefs.Load();
   Check(p.DelaySeconds==5&&p.Seconds==3&&p.KeysText[7]=="Ctrl+F9"&&p.Parse()[8]==0,"independent delay and bindings");
   Check(!p.Microphone,"silent by default");
   var inputs=AudioInput.Parse("[in] \"Camera\" (video)\n[in] Alternative name \"@device_camera\"\n"+
    "[in] \"USB Mic\" (audio)\n[in] Alternative name \"@device_cm_a\\wave_1\"\n"+
    "[in] \"USB Mic\" (audio)\n[in] Alternative name \"@device_cm_a\\wave_2\"\n");
   Check(inputs.Count==2&&inputs[0].Name!=inputs[1].Name,"audio devices only, duplicate labels");
   Check(!AudioInput.Valid("")&&!AudioInput.Valid("default")&&!AudioInput.Valid("@device_bad\""),"no default or malformed input");
   Check(AudioInput.Arguments(inputs[1].Id).StartsWith(" -f dshow -audio_buffer_size 30 -i "),"low-latency DirectShow input");
   Check(AudioInput.Arguments(inputs[1].Id).Contains("\"audio=@device_cm_a\\wave_2\""),"target specific device");
   p.Microphone=true;p.Save();
   Check(!Prefs.Load().Microphone,"require an explicit microphone");
   p.InputId=inputs[1].Id;p.InputName=inputs[1].Name;p.Save();
   Check(Prefs.Load().Microphone&&Prefs.Load().InputId==p.InputId&&Prefs.Load().InputName==p.InputName,"remember microphone opt-in");
   File.WriteAllLines(Prefs.FileName,File.ReadAllLines(Prefs.FileName).Take(17).ToArray());
   Check(!Prefs.Load().Microphone,"old default mic opt-in needs setup");
   var previous=File.ReadAllLines(Prefs.FileName).Take(16).ToArray();
   File.WriteAllLines(Prefs.FileName,previous);
   Check(!Prefs.Load().Microphone,"older settings stay silent");
   legacy[3]="Alt+Shift+Control+4";
   File.WriteAllLines(Prefs.FileName,legacy);
   p=Prefs.Load();
   Check(p.Parse()[7]==0&&p.Parse()[1]==(52<<8|7)&&p.Parse()[8]!=0,"existing delay conflict");
   legacy[3]="Alt+Shift+E";
   File.WriteAllLines(Prefs.FileName,legacy);
   p=Prefs.Load();
   Check(p.Parse()[6]==0&&p.KeysText[1]==legacy[3],"existing shortcut conflict");
   File.WriteAllLines(Prefs.FileName,legacy.Concat(new[]{"Shift+Alt+P"}));
   Check(Prefs.Load().Parse()[6]==(80<<8|5),"keep old default on conflict");
  }finally{File.Delete(Prefs.FileName);}
  Console.WriteLine("Recent edit gesture and shortcut settings passed");
 }
}
