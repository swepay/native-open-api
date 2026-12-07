using System.Text.Json.Nodes;
using Shouldly;

namespace Native.OpenApi.Tests;

/// <summary>
/// swepay/native-open-api#60: a document loaded from YAML (the real path for generated
/// partials, via <see cref="OpenApiDocumentLoaderBase.LoadFromYaml"/>) carries every scalar —
/// including the <c>x-no-content: true</c> marker — as a JSON string, not a JSON boolean,
/// because <c>YamlDeserializer.Deserialize&lt;object&gt;</c> has no target type to coerce to.
/// Unlike <see cref="OpenApiLinterTests"/>, which builds the document directly in JSON, these
/// tests go through the actual YAML loader so the string-typed marker is exercised end to end.
/// </summary>
public sealed class OpenApiLinterYamlNoContentMarkerTests
{
    private const string UserinfoYamlTemplate = """
        openapi: "3.1.0"
        paths:
          /v1/userinfo:
            get:
              security:
                - JwtBearer: []
              responses:
                '200':
                  $ref: '#/components/responses/Success'
                '401':
                  description: Unauthorized
                  x-no-content: {0}
        """;

    [Theory]
    [InlineData("true")]
    [InlineData("True")]
    [InlineData("'true'")]
    public void Lint_ShouldNotReturnError_WhenNoContentMarkerComesFromYaml(string yamlMarker)
    {
        // Arrange
        var yaml = UserinfoYamlTemplate.Replace("{0}", yamlMarker);
        var part = YamlDocumentLoader.LoadSingle("identity", yaml);
        var linter = new OpenApiLinter(OpenApiLintOptions.Empty);

        // Act
        var errors = linter.Lint(part.Name, part.Root);

        // Assert
        errors.ShouldNotContain(e => e.Contains("content required"));
    }

    [Fact]
    public void Lint_ShouldReturnError_WhenNoContentMarkerIsFalseInYaml()
    {
        // Arrange — the marker itself must still be honored, not just "any string disables
        // the check": an explicit `x-no-content: false` keeps the response subject to the rule.
        var yaml = UserinfoYamlTemplate.Replace("{0}", "false");
        var part = YamlDocumentLoader.LoadSingle("identity", yaml);
        var linter = new OpenApiLinter(OpenApiLintOptions.Empty);

        // Act
        var errors = linter.Lint(part.Name, part.Root);

        // Assert
        errors.ShouldContain(e => e.Contains("content required") && e.Contains("401"));
    }

    [Fact]
    public void Lint_ShouldReturnError_WhenNoContentMarkerIsAnArbitraryStringInYaml()
    {
        // Arrange — a marker that is neither a boolean nor the literal words "true"/"false"
        // must not be treated as an opt-out; it falls back to requiring `content`, same as
        // today's behavior for any other unrecognized value.
        var yaml = UserinfoYamlTemplate.Replace("{0}", "maybe");
        var part = YamlDocumentLoader.LoadSingle("identity", yaml);
        var linter = new OpenApiLinter(OpenApiLintOptions.Empty);

        // Act
        var errors = linter.Lint(part.Name, part.Root);

        // Assert
        errors.ShouldContain(e => e.Contains("content required") && e.Contains("401"));
    }

    /// <summary>
    /// Minimal concrete loader that exercises the real YAML → JSON conversion in
    /// <see cref="OpenApiDocumentLoaderBase"/> without touching any embedded resource or disk
    /// I/O — <see cref="OpenApiDocumentLoaderBase.LoadFromYaml"/> only needs the resource
    /// reader to satisfy the base constructor.
    /// </summary>
    private sealed class YamlDocumentLoader : OpenApiDocumentLoaderBase
    {
        private YamlDocumentLoader()
            : base(new OpenApiResourceReader(typeof(YamlDocumentLoader).Assembly, "Native.OpenApi.Tests."))
        {
        }

        public override IReadOnlyList<OpenApiDocumentPart> LoadCommon() => [];

        public override IReadOnlyList<OpenApiDocumentPart> LoadPartials() => [];

        public static OpenApiDocumentPart LoadSingle(string name, string yaml) => LoadFromYaml(name, yaml);
    }
}
