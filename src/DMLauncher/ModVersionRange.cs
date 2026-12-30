using System.Text.RegularExpressions;
namespace DMLauncher;

internal static class ModVersionRange
{
 internal static bool? Matches(string version,string expression)
 {
  expression=expression.Trim();
  if(expression is "" or "*")return true;
  if(expression.Contains("||"))return Or(expression.Split("||").Select(x=>Matches(version,x)));
  if(expression.StartsWith('[')||expression.StartsWith('('))
  {
   if(expression.EndsWith(']') && expression.StartsWith('[') && !expression.Contains(','))return version==expression[1..^1];
   if(expression.Length<3 || expression[^1] is not (']' or ')'))return null;
   var bounds=expression[1..^1].Split(',').Select(value=>value.Trim()).ToArray();if(bounds.Length!=2)return null;
   return And(new[]{bounds[0].Length==0?true:Compare(version,bounds[0],expression[0]=='['?">=":">"),bounds[1].Length==0?true:Compare(version,bounds[1],expression[^1]==']'?"<=":"<")});
  }
  var parts=expression.Split(' ',StringSplitOptions.RemoveEmptyEntries);
  if(parts.Length>1)return And(parts.Select(x=>Matches(version,x)));
  var match=Regex.Match(expression,@"^(>=|<=|>|<|=|\^|~)?([0-9]+(?:\.[0-9xX*]+)*(?:-[0-9A-Za-z.-]*)?(?:\+[0-9A-Za-z.-]+)?)$");
  if(!match.Success)return expression.StartsWith('=')?version==expression[1..]:expression.Length>0 && "<>~^".Contains(expression[0])?null:version==expression;
  var op=match.Groups[1].Value;var wanted=match.Groups[2].Value;
  if(wanted.IndexOfAny(['*','x','X'])>=0)
  {
   if(op is not ("" or "="))return null;
   var fields=wanted.Split('.');var index=Array.FindIndex(fields,x=>x is "*" or "x" or "X");
   if(index<0 || fields.Skip(index).Any(x=>x is not ("*" or "x" or "X")))return null;
   if(index==0)return true;
   if(!Numbers(string.Join('.',fields.Take(index)),out var lower,out _))return null;
   var upper=(long[])lower.Clone();upper[index-1]++;for(var i=index;i<upper.Length;i++)upper[i]=0;
   return And([Compare(version,string.Join('.',lower)+"-",">="),Compare(version,string.Join('.',upper)+"-","<")]);
  }
  if(op is "^" or "~")
  {
   if(!Numbers(wanted,out var nums,out _))return null;
   var count=wanted.Split('.').Length;
   var pivot=op=="~"?(count==1?0:1):0;
   var upper=(long[])nums.Clone();upper[pivot]++;for(var i=pivot+1;i<upper.Length;i++)upper[i]=0;
   return And([Compare(version,wanted,">="),Compare(version,string.Join('.',upper)+"-","<")]);
  }
  return Compare(version,wanted,op.Length==0?"=":op);
 }
 static bool? Compare(string first,string second,string op)
 {
  if(first==second)return op is "=" or ">=" or "<=";
  if(!Numbers(first,out var a,out var ap)||!Numbers(second,out var b,out var bp))return null;
  var cmp=0;for(var i=0;i<Math.Max(a.Length,b.Length) && cmp==0;i++)cmp=(i<a.Length?a[i]:0).CompareTo(i<b.Length?b[i]:0);
  if(cmp==0)
  {
   if(ap is null)cmp=bp is null?0:1;else if(bp is null)cmp=-1;
   else if(ap.Length==0)cmp=bp.Length==0?0:-1;else if(bp.Length==0)cmp=1;
   else
   {
    var aa=ap.Split('.');var bb=bp.Split('.');
    for(var i=0;i<Math.Min(aa.Length,bb.Length)&&cmp==0;i++)
     cmp=long.TryParse(aa[i],out var ai)?long.TryParse(bb[i],out var bi)?ai.CompareTo(bi):-1:long.TryParse(bb[i],out _)?1:string.CompareOrdinal(aa[i],bb[i]);
    if(cmp==0)cmp=aa.Length.CompareTo(bb.Length);
   }
  }
  return op switch {"="=>cmp==0,">="=>cmp>=0,"<="=>cmp<=0,">"=>cmp>0,"<"=>cmp<0,_=>null};
 }
 static bool Numbers(string value,out long[] numbers,out string? prerelease)
 {
  numbers=[];prerelease=null;value=value.Split('+')[0];var split=value.Split('-',2);if(split.Length==2)prerelease=split[1];
  var parts=split[0].Split('.');if(parts.Length>32)return false;numbers=new long[Math.Max(3,parts.Length)];
  for(var i=0;i<parts.Length;i++)if(!long.TryParse(parts[i],out numbers[i])||numbers[i]<0)return false;
  return true;
 }
 static bool? And(IEnumerable<bool?> values){var list=values.ToArray();return list.Contains(false)?false:list.Contains(null)?null:true;}
 static bool? Or(IEnumerable<bool?> values){var list=values.ToArray();return list.Contains(true)?true:list.Contains(null)?null:false;}
}
