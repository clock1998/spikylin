using Spikylin.Features.Blog;

namespace Spikylin.Tests.Blog;

public class MarkdigMarkdownServiceTests
{
    private readonly MarkdigMarkdownService service = new();

    [Fact]
    public void Parse_ReadsFrontMatterAndRendersBody()
    {
        const string markdown = """
            ---
            title: Hello World
            description: A short description
            date: 2024-05-06
            tags:
            - dotnet
            - docker
            published: false
            featured: true
            ---
            # Heading

            Some **bold** text.
            """;

        var result = service.Parse(markdown);

        Assert.Equal("Hello World", result.Meta.Title);
        Assert.Equal("A short description", result.Meta.Description);
        Assert.Equal(new DateTime(2024, 5, 6), result.Meta.Date);
        Assert.Equal(["dotnet", "docker"], result.Meta.Tags);
        Assert.False(result.Meta.Published);
        Assert.True(result.Meta.Featured);
        Assert.Contains("<strong>bold</strong>", result.Html);
        Assert.DoesNotContain("title: Hello World", result.Html);
    }

    [Fact]
    public void Parse_WithoutFrontMatter_UsesDefaultMetadata()
    {
        var result = service.Parse("Just text");

        Assert.Equal(string.Empty, result.Meta.Title);
        Assert.Empty(result.Meta.Tags);
        Assert.True(result.Meta.Published);
        Assert.Contains("Just text", result.Html);
    }

    [Fact]
    public void Parse_WithMalformedYaml_FallsBackToDefaultMetadata()
    {
        const string markdown = "---\ntitle: [unterminated\n---\nBody";

        var result = service.Parse(markdown);

        Assert.Equal(string.Empty, result.Meta.Title);
        Assert.Empty(result.Meta.Tags);
        Assert.Contains("Body", result.Html);
    }

    [Fact]
    public void Parse_RendersMermaidBlocksWithMermaidClass()
    {
        const string markdown = """
            ```mermaid
            graph TD
              A-->B
            ```
            """;

        var result = service.Parse(markdown);

        // The layout's mermaid script initializes every element with the "mermaid" class.
        Assert.Contains("class=\"mermaid\"", result.Html);
        Assert.Contains("graph TD", result.Html);
        Assert.DoesNotContain("language-mermaid", result.Html);
    }

    [Fact]
    public void Parse_NullMarkdown_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => service.Parse(null!));
    }
}
