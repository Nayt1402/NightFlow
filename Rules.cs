using System;
using System.Text.RegularExpressions;
static class SourceRules {
 public static int Music(string source){
  string id=(source??"").ToLowerInvariant();
  if(id.Contains("spotify")||id.Contains("applemusic")||id.Contains("soundcloud")||id.Contains("deezer")||id.Contains("tidal")||id.Contains("music.youtube")||id.Contains("youtube.music")||(id.Contains("яндекс")&&id.Contains("музык"))||(id.Contains("yandex")&&id.Contains("music")))return 3;
  return id.Contains("music")||id.Contains("foobar2000")||id.Contains("aimp")?2:0;
 }
 public static bool Browser(string source){
  string id=(source??"").ToLowerInvariant();
  return Music(id)==0 && (id.Contains("chrome")||id.Contains("firefox")||id.Contains("edge")||id.Contains("opera")||id.Contains("brave")||id.Contains("browser")||Regex.IsMatch(id,"^[0-9a-f]{16}$"));
 }
 public static int Rank(string app,bool playing,bool music,bool video,double length,bool hasArtist,bool hasAlbum,bool same,bool pinned,bool current){
  bool finite=length>0&&length<86400;
  int dedicated=Music(app);
  int kind=dedicated>0?5:!video&&music&&finite&&hasArtist?4:!video&&finite&&hasAlbum?3:finite?2:1;
  int result=playing?kind*100+100:kind*10;
  if(same&&pinned)result=Math.Max(result,kind>=4?545:kind==3?425:320);
  if(same)result+=12;
  if(current)result+=3;
  return result;
 }
 public static bool Keep(double before,double incoming,bool same,bool paused,bool pinned){
  return same&&before>0&&incoming<=0&&(paused||pinned);
 }
}
static class VolumeRules {
 public static bool IsVolume(string text){
  var s=(text??"").ToLowerInvariant();
  return (s.Contains("volume")||s.Contains("громк")||s.Contains("lautstärke")||s.Contains("volumen"))&&
   !s.Contains("seek")&&!s.Contains("позици")&&!s.Contains("перемот")&&!s.Contains("speed")&&!s.Contains("микрофон")&&!s.Contains("microphone");
 }
}
