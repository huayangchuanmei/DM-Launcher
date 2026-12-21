using System.IO;
namespace DMLauncher;
internal static class ForgeRuntimeRepair
{
 internal static async Task<bool> EnsureAsync(GameInstance instance,string library,Func<Task> reinstall,CancellationToken token)
 {
  try{ForgeRuntimeCheck.Validate(instance.GameDirectory,instance.VersionId,library);return false;}
  catch(IOException)
  {
   token.ThrowIfCancellationRequested();await reinstall().ConfigureAwait(false);token.ThrowIfCancellationRequested();
   ForgeRuntimeCheck.Validate(instance.GameDirectory,instance.VersionId,library);return true;
  }
 }
}
