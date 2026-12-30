using System.Text.RegularExpressions;

namespace DMLauncher;

internal static class RoomJavaMirrors
{
 internal static IReadOnlyList<Uri> Candidates(Uri source)
 {
  if(!Safe(source)||source.Host!="github.com"||source.Query.Length!=0||source.Fragment.Length!=0)return [];
  var match=Regex.Match(source.AbsolutePath,@"^/adoptium/temurin(?<major>[0-9]{1,3})-binaries/releases/download/(?<tag>[^/]+)/(?<file>OpenJDK[^/]+\.zip)$");
  if(!match.Success)return [];
  var major=match.Groups["major"].Value;var tag=Uri.UnescapeDataString(match.Groups["tag"].Value);var file=Uri.UnescapeDataString(match.Groups["file"].Value);
  var name=Regex.Match(file,@"^OpenJDK(?<major>[0-9]+)U-jre_(?<arch>x64|x86-32|aarch64)_windows_hotspot_[A-Za-z0-9._+-]+\.zip$");
  if(!name.Success||name.Groups["major"].Value!=major||!Regex.IsMatch(tag,@"^jdk[A-Za-z0-9._+-]+$"))return [];
  var candidates=new List<Uri>();
  if(major is "8" or "11" or "17" or "21")candidates.Add(new Uri($"https://mirrors.ustc.edu.cn/github-release/adoptium/temurin{major}-binaries/{Uri.EscapeDataString(tag)}/{Uri.EscapeDataString(file)}"));
  candidates.Add(new Uri($"https://mirrors.tuna.tsinghua.edu.cn/Adoptium/{major}/jre/{name.Groups["arch"].Value}/windows/{Uri.EscapeDataString(file)}"));
  candidates.Add(source);return candidates;
 }
 internal static bool Trusted(Uri address)
 {
  if(!Safe(address))return false;
  if(address.Host is "github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com")return true;
  if(address.Host is "mirrors.ustc.edu.cn" or "ipv4.mirrors.ustc.edu.cn")
   return Regex.IsMatch(address.AbsolutePath,@"^/github-release/adoptium/temurin(?:8|11|17|21)-binaries/[^/]+/OpenJDK[^/]+\.zip$");
  return address.Host is "mirrors.tuna.tsinghua.edu.cn" or "mirrors4.tuna.tsinghua.edu.cn"
   &&Regex.IsMatch(address.AbsolutePath,@"^/Adoptium/[0-9]{1,3}/jre/(?:x64|x86-32|aarch64)/windows/OpenJDK[^/]+\.zip$");
 }
 static bool Safe(Uri address)=>address.IsAbsoluteUri&&address.Scheme=="https"&&address.IsDefaultPort&&address.UserInfo.Length==0;
}
