using System.Xml.Linq;
using FluentAssertions;
using FluentAssertions.Execution;
using Xunit;
using Workbench.Commands.Badge;
using Workbench.Shared;

namespace Test;

public class TestBadge : TestBase
{
    private const string LINES = "\"line_total\": 4, \"line_covered\": 3, \"line_percent\": 75.0";
    private const string FUNCTIONS = "\"function_total\": 2, \"function_covered\": 2, \"function_percent\": 100.0";
    private const string BRANCHES = "\"branch_total\": 10, \"branch_covered\": 1, \"branch_percent\": 10.0";

    private readonly Dir cwd = Dir.CurrentDirectory;
    private readonly Dir output = Dir.CurrentDirectory.GetSubDirs("docs", "generated");

    [Fact]
    public void if_summary_is_valid_then_badges_should_show_coverage()
    {
        vfs.CreateDirectory(output);

        var badges = GenerateBadges($"{{ {LINES}, {FUNCTIONS}, {BRANCHES} }}");
        using (new AssertionScope(log.Print()))
        {
            log.ErrorsAndWarnings.Should().BeEmpty();
            badges.Should().BeEquivalentTo(
                "line.svg: 3/4", "line_percentage.svg: 75%",
                "function.svg: 2/2", "function_percentage.svg: 100%",
                "branch.svg: 1/10", "branch_percentage.svg: 10%");
        }
    }

    [Theory]
    [InlineData(null)] // missing file
    [InlineData("")]
    [InlineData("{ \"line_total\": 4, ")]
    [InlineData("{ \"files\": [] }")] // not a summary, but the report from gcovr --json
    public void if_summary_is_not_usable_then_badges_should_show_error(string? summary)
    {
        vfs.CreateDirectory(output);

        var badges = GenerateBadges(summary);
        using (new AssertionScope(log.Print()))
        {
            log.ErrorsAndWarnings.Should().NotBeEmpty();
            badges.Should().BeEquivalentTo(
                "line.svg: error", "line_percentage.svg: error",
                "function.svg: error", "function_percentage.svg: error",
                "branch.svg: error", "branch_percentage.svg: error");
        }
    }

    [Fact]
    public void if_only_functions_are_missing_then_only_those_badges_should_show_error()
    {
        vfs.CreateDirectory(output);

        // gcovr 5.0 doesn't write function coverage
        var badges = GenerateBadges($"{{ {LINES}, {BRANCHES} }}");
        using (new AssertionScope(log.Print()))
        {
            log.ErrorsAndWarnings.Should().ContainSingle();
            badges.Should().BeEquivalentTo(
                "line.svg: 3/4", "line_percentage.svg: 75%",
                "function.svg: error", "function_percentage.svg: error",
                "branch.svg: 1/10", "branch_percentage.svg: 10%");
        }
    }

    [Fact]
    public void if_output_folder_is_missing_then_it_should_be_created()
    {
        var badges = GenerateBadges(null);
        badges.Should().HaveCount(6);
    }

    // returns the name and the value of all generated badges
    private string[] GenerateBadges(string? summary)
    {
        if (summary != null)
        {
            vfs.AddContent(cwd.GetFile("json_summary.json"), summary);
        }

        var input = Cli.RequireFile(vfs, cwd, log, "json_summary.json", "input file");
        BadgeCoverage.Convert(log, vfs, input, output);

        return output.EnumerateFiles(vfs)
            .Select(f => $"{f.Name}: {XElement.Parse(f.ReadAllText(vfs)).Elements().Last().Value}")
            .ToArray();
    }
}
