using System.Xml.Linq;
using Xunit;

namespace Pmg.UnitTests;

public sealed class ArchitectureTests
{
    [Theory]
    [InlineData("Domain", "")]
    [InlineData("Application", "Domain")]
    [InlineData("Infrastructure", "Application,Domain")]
    [InlineData("Api", "Application,Infrastructure")]
    public void DirectDependencies(string project, string expected)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !Directory.Exists(Path.Combine(root.FullName, "src"))) root = root.Parent;
        Assert.NotNull(root);
        var name = "Pmg." + project;
        var xml = XDocument.Load(Path.Combine(root.FullName, "src", name, name + ".csproj"));
        var actual = xml.Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value)).Order();
        Assert.Equal(expected.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => "Pmg." + x), actual);
        if (project is "Domain" or "Application")
        {
            Assert.Empty(xml.Descendants("FrameworkReference"));
            Assert.DoesNotContain(xml.Descendants("PackageReference"), p =>
                p.Attribute("Include")!.Value.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
        }
    }
}
