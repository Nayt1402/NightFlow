using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Media.Control;
using Windows.Foundation;
using System.Linq;
using Windows.Storage.Streams;
using System.IO;
using System.Drawing;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
class Media {
 GlobalSystemMediaTransportControlsSessionManager manager;
 GlobalSystemMediaTransportControlsSession session;
 DateTime lastSeen=DateTime.MinValue;
 public string Title="NightFlow",Artist="Включи музыку или видео";
 public bool Paused=true;
 public Bitmap Cover;
 public string Key="",Source="",SongArtist="",Album="";
 public bool CanSeek;
 public double Rate=1;
 long retry;
 public async Task Art(GlobalSystemMediaTransportControlsSessionMediaProperties t){
  if(t?.Thumbnail==null || Cover!=null || Environment.TickCount<retry)return;
  retry=Environment.TickCount+4000L;
  try {
   using(var stream=await Wait(t.Thumbnail.OpenReadAsync())){
    if(stream.Size==0 || stream.Size>16000000)return;
    using(var reader=new DataReader(stream.GetInputStreamAt(0))){
     var n=await Wait<uint>(reader.LoadAsync((uint)stream.Size));
     var bytes=new byte[n];reader.ReadBytes(bytes);
     Cover=await Task.Run(()=>{
      using(var ms=new MemoryStream(bytes))
      using(var img=Image.FromStream(ms)){
       var result=new Bitmap(384,384);
       int d=Math.Min(img.Width,img.Height);
       using(var g=Graphics.FromImage(result))g.DrawImage(img,new Rectangle(0,0,384,384),(img.Width-d)/2,(img.Height-d)/2,d,d,GraphicsUnit.Pixel);
       return result;
      }
     });
    }
   }
  } catch(Exception e){System.Diagnostics.Debug.WriteLine(e);}
 }
 public double Position,Duration,start;
 static async Task<T> Wait<T>(IAsyncOperation<T> operation,int max=120){
  int i=0;
  while(operation.Status==AsyncStatus.Started){
   if(++i>max){operation.Cancel();throw new TimeoutException();}
   await Task.Delay(25);
  }
  return operation.GetResults();
 }
 sealed class Entry {
  public Session Value;
  public string App,Mark;
  public GlobalSystemMediaTransportControlsSessionMediaProperties Track;
  public bool Playing,CanSeek,Music,Video;
  public double Duration,Position,Start,Speed=1;
  public int Score;
 }
 bool pinned;
 public void Hold(){pinned=true;}
 public Session Selected=>session;
 public bool Protected=>pinned||SourceRules.Music(Source)>0;
 readonly System.Collections.Generic.Dictionary<Session,GlobalSystemMediaTransportControlsSessionMediaProperties> known=new System.Collections.Generic.Dictionary<Session,GlobalSystemMediaTransportControlsSessionMediaProperties>();
 async Task<Entry> Observe(Session s,bool current,bool refresh){
  try{
   var v=new Entry{Value=s,App=s.SourceAppUserModelId??""};
   var p=s.GetPlaybackInfo();
   v.Playing=p?.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
   v.Speed=p?.PlaybackRate??1;if(v.Speed<=0||double.IsNaN(v.Speed)||double.IsInfinity(v.Speed))v.Speed=1;
   v.CanSeek=p?.Controls?.IsPlaybackPositionEnabled==true;
   try{
    var t=s.GetTimelineProperties();
    if(t!=null){
     v.Start=t.StartTime.TotalSeconds;
     v.Duration=Math.Max(0,t.EndTime.TotalSeconds-v.Start);
     var x=t.Position.TotalSeconds-v.Start;
     if(v.Playing&&t.LastUpdatedTime.Year>=2000)x+=Math.Max(0,(DateTimeOffset.UtcNow-t.LastUpdatedTime).TotalSeconds)*v.Speed;
     v.Position=Math.Max(0,Math.Min(x,v.Duration));
    }
   }catch{}
   if(!known.TryGetValue(s,out v.Track)||refresh){
    try{
     var props=await Wait(s.TryGetMediaPropertiesAsync(),26);
     if(!string.IsNullOrWhiteSpace(props?.Title))known[s]=v.Track=props;
    }catch{}
   }
   var kind=v.Track?.PlaybackType??p?.PlaybackType;
   v.Music=kind==Windows.Media.MediaPlaybackType.Music;
   v.Video=kind==Windows.Media.MediaPlaybackType.Video;
   var artist=(string.IsNullOrWhiteSpace(v.Track?.Artist)?v.Track?.AlbumArtist:v.Track.Artist)??"";
   v.Mark=v.App+"|"+v.Track?.Title+"|"+(artist==""?v.App:artist);
   bool same=v.App==Source&&(v.Mark==Key||s==session||SourceRules.Music(v.App)>0);
   v.Score=SourceRules.Rank(v.App,v.Playing,v.Music,v.Video,v.Duration,artist!="",!string.IsNullOrWhiteSpace(v.Track?.AlbumTitle),same,pinned,current);
   if(s==session)v.Score+=4;
   if(p?.Controls!=null&&(p.Controls.IsPlayEnabled||p.Controls.IsPlayPauseToggleEnabled||p.Controls.IsPauseEnabled))v.Score+=12;
   if(v.Mark==Key)v.Score+=5;
   return v;
  }catch{return null;}
 }
 public async Task Read(bool refresh){
  if(manager==null)manager=await Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
  Session[] all;
  Session current;
  try{
   all=manager.GetSessions().ToArray();current=manager.GetCurrentSession();
  }catch{manager=null;throw;}
  if(all.Length==0&&current!=null)all=new[]{current};
  foreach(var s in known.Keys.ToArray())if(!all.Contains(s))known.Remove(s);
  var candidates=(await Task.WhenAll(all.Select(s=>Observe(s,s==current,refresh)))).Where(e=>e!=null).OrderByDescending(e=>e.Score).ToArray();
  var winner=candidates.FirstOrDefault();
  bool missing=Source!=""&&!candidates.Any(e=>e.App==Source);
  if(missing&&Protected&&(winner==null||winner.Score<500)){
   if((DateTime.UtcNow-lastSeen).TotalSeconds<5||SourceWindow.Exists(Source,Title)){
    Paused=true;CanSeek=false;return;
   }
  }
  if(winner==null){
   if((DateTime.UtcNow-lastSeen).TotalSeconds<3)return;
   Source=SongArtist=Album=Key="";session=null;Cover=null;CanSeek=false;Title="NightFlow";Artist="Включи музыку или видео";Position=Duration=0;Paused=true;pinned=false;return;
  }
  lastSeen=DateTime.UtcNow;
  bool uncertain=winner.App==Source&&winner.Track!=null&&winner.Track.Title==Title&&winner.Duration<=0&&!winner.Playing&&Duration>0;
  bool same=winner.App==Source&&(winner.Mark==Key||winner.Track==null||uncertain);
  if(!same)pinned=false;
  bool wasPlaying=!Paused;
  session=winner.Value;Source=winner.App;Paused=!winner.Playing;
  if(!Paused&&(SourceRules.Music(Source)>0||winner.Music&&winner.Duration>0))pinned=true;
  if(same&&wasPlaying&&Paused&&SourceRules.Music(Source)>0)pinned=true;
  if(!uncertain&&(winner.Track!=null||!same)){
   var track=winner.Track;Title=track?.Title??"NightFlow";
   SongArtist=(string.IsNullOrWhiteSpace(track?.Artist)?track?.AlbumArtist:track.Artist)??"";
   Artist=SongArtist==""?Source:SongArtist;Album=track?.AlbumTitle??"";
   if(winner.Mark!=Key){Cover=null;Key=winner.Mark;retry=long.MinValue;}
   if(track!=null)await Art(track);
  }
  Rate=winner.Speed;
  if(SourceRules.Keep(Duration,winner.Duration,same,Paused,pinned))return;
  CanSeek=winner.CanSeek;start=winner.Start;Duration=winner.Duration;
  if(!(same&&Paused&&Position>1&&winner.Position==0&&!winner.CanSeek))Position=winner.Position;
 }
 public static async Task<bool> Send(Session selected,int action,double time,double startAt,bool resume){
  if(selected==null)return false;
  try{
   if(action==0)return await Wait(selected.TrySkipPreviousAsync(),38);
   if(action==2)return await Wait(selected.TrySkipNextAsync(),38);
   if(action==3)return await Wait(selected.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(startAt+time).Ticks),38);
   var p=selected.GetPlaybackInfo();
   bool direct=resume?p?.Controls?.IsPlayEnabled==true:p?.Controls?.IsPauseEnabled==true;
   if(direct||p?.Controls?.IsPlayPauseToggleEnabled!=true){
    bool ok=resume?await Wait(selected.TryPlayAsync(),38):await Wait(selected.TryPauseAsync(),38);
    if(ok||p?.Controls?.IsPlayPauseToggleEnabled!=true)return ok;
   }
   var updated=selected.GetPlaybackInfo();
   if(updated!=null&&(updated.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)==resume)return true;
   return await Wait(selected.TryTogglePlayPauseAsync(),38);
  }catch{return false;}
 }
}
static class MatchApp {
 static string Normalize(string s)=>System.Text.RegularExpressions.Regex.Replace((s??"").ToLowerInvariant().Replace(".exe",""),"[^a-z0-9а-я]","");
 public static int Score(string source,string exe,string aumid,string session,string label){
  if(string.IsNullOrWhiteSpace(source)||string.IsNullOrWhiteSpace(exe))return 0;
  if(string.Equals(source,aumid,StringComparison.OrdinalIgnoreCase))return 100;
  string s=Normalize(source),p=Normalize(exe);
  if(p.Length<3||s.Length<3)return 0;
  if(s==p)return 95;
  string family=source.Split('!')[0];
  if(family.Length>9&&family.Contains("_")&&session.IndexOf(family,StringComparison.OrdinalIgnoreCase)>=0)return 92;
  if((s.Contains("yandex")&&s.Contains("music"))||s.Contains("яндексмузык"))return p=="yandexmusic"||p=="yandexdesktopmusic"||p=="яндексмузыка"?91:0;
  if(s.Contains("spotify"))return p=="spotify"?91:0;
  if(s.Contains("applemusic"))return p=="applemusic"?91:0;
  if(s.Contains("firefox")||s.StartsWith("308046b0af4a39cb"))return p=="firefox"?90:0;
  if(s.Contains("chrome"))return p=="chrome"?90:0;
  if(s.Contains("msedge")||s.Contains("microsoftedge"))return p=="msedge"?90:0;
  if(s.Contains("yandexbrowser")&&p=="browser"&&Normalize(session).Contains("yandex"))return 85;
  if(p.Length>=5&&p!="browser"&&p!="music"&&s.EndsWith(p,StringComparison.Ordinal))return 80;
  if(!string.IsNullOrEmpty(label)&&Normalize(label)==s)return 75;
  return 0;
 }
}
