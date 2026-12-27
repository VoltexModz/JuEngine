using Xunit;
namespace JuLab.AssetTests;
public sealed class ArchiveFactAttribute : FactAttribute
{
    public ArchiveFactAttribute(){
        if(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JU_ORIGINAL_STG")))
            Skip="Set JU_ORIGINAL_STG to run tests using a local archive.";
    }
}
