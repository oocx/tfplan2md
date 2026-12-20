using AwesomeAssertions;
using JsonEmbedGenerator;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the build-time stylesheet bundling directly, with inputs the placeholder CSS files do not cover: component
/// files, files outside the layer layout, a style end tag, and CSS the minifier must not change in meaning.
/// Related feature: docs/features/171-html-output/architecture.md (§3.5.2, Source and build).
/// </summary>
public class StylesheetBundlerTests
{
    [Test]
    [Arguments("src/HtmlGeneration/Assets/css/reset.css", 0)]
    [Arguments("src/HtmlGeneration/Assets/css/print.css", 7)]
    [Arguments("src/HtmlGeneration/Assets/css/components/summary.css", 4)]
    [Arguments("src/HtmlGeneration/Assets/css/components.css", -1)]
    [Arguments("src/HtmlGeneration/Assets/css/theme.css", -1)]
    [Arguments("src/HtmlGeneration/Assets/css/extra/reset.css", -1)]
    [Arguments("src/HtmlGeneration/Assets/reset.css", -1)]
    public void LayerOf_Path_FindsTheLayer(string path, int layer)
    {
        StylesheetBundler.LayerOf(path).Should().Be(layer);
    }

    [Test]
    public void Check_FileOutsideTheLayout_IsUnknownLayer()
    {
        StylesheetBundler.Check("css/theme.css", "a{}").Should().Be(StylesheetBundler.Problem.UnknownLayer);
    }

    [Test]
    [Arguments("@layer base{a::after{content:\"</style>\"}}")]
    [Arguments("@layer base{/* </STYLE */}")]
    public void Check_StyleEndTag_IsRefusedInAnyCase(string text)
    {
        StylesheetBundler.Check("css/base.css", text).Should().Be(StylesheetBundler.Problem.StyleEndTag);
    }

    [Test]
    public void Combine_Files_OrdersByLayerThenComponentName()
    {
        var css = StylesheetBundler.Combine([
            ("css/print.css", "@layer print{}"),
            ("css/components/summary.css", "@layer components{.summary{}}"),
            ("css/reset.css", "@layer reset{}"),
            ("css/components/attr-diff.css", "@layer components{.attr-diff{}}"),
            ("css/state.css", "@layer state{}"),
        ]);

        css.Should().Be("@layer reset,tokens,base,layout,components,state,utilities,print;"
            + "@layer reset{}@layer components{.attr-diff{}}@layer components{.summary{}}@layer state{}"
            + StylesheetBundler.FacetRules() + "@layer print{}");
    }

    [Test]
    public void Hash_IsTheBase64Sha256OfTheUtf8Text()
    {
        // printf '%s' 'a{}' | openssl dgst -sha256 -binary | base64
        StylesheetBundler.Hash("a{}").Should().Be("X1RutGBrXCt9KkSaXMK7tHftWiRscFHOhxsS8tv8hBk=");
    }

    [Test]
    [Arguments("/* c */ a  {\n  color : red ;\n}\n", "a{color :red;}")]
    [Arguments("a :hover, b > c ~ d { x: 1 }", "a :hover,b>c~d{x:1}")]
    [Arguments("a{width:calc(1px + 2px - 3px)}", "a{width:calc(1px + 2px - 3px)}")]
    [Arguments("a::after{content:\"/* kept */  { ; }\"}", "a::after{content:\"/* kept */  { ; }\"}")]
    [Arguments("a::after{content:'it\\'s  \\\\'}", "a::after{content:'it\\'s  \\\\'}")]
    [Arguments("@container (width >= 40rem) { a{} }", "@container (width>= 40rem){a{}}")]
    [Arguments("a/**/b{}", "a b{}")]
    [Arguments("@media print and (color) { a{} }", "@media print and (color){a{}}")]
    public void Minify_Css_RemovesOnlyInsignificantWhitespaceAndComments(string css, string expected)
    {
        CssMinifier.Minify(css).Should().Be(expected);
    }
}
