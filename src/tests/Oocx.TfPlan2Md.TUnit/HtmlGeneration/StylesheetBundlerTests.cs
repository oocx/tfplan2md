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
    [Arguments("src/HtmlGeneration/Assets/css/utilities.css", 6)]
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
            ("css/utilities.css", "@layer utilities{}"),
            ("css/components/summary.css", "@layer components{.summary{}}"),
            ("css/reset.css", "@layer reset{}"),
            ("css/components/attr-diff.css", "@layer components{.attr-diff{}}"),
            ("css/state.css", "@layer state{}"),
        ]);

        css.Should().Be("@layer reset,tokens,base,layout,components,state,utilities;"
            + "@layer reset{}@layer components{.attr-diff{}.summary{}}@layer state{}"
            + StylesheetBundler.FacetRules() + "@layer utilities{}");
    }

    [Test]
    [Arguments("@layer components{.b{}}@property --c{}")]
    [Arguments("@media screen{@layer components{.b{}}}")]
    [Arguments("@layer components{.b::after{content:'}'}}")]
    public void Combine_FileThatIsMoreThanOneBlock_StaysAsItIs(string other)
    {
        var css = StylesheetBundler.Combine([("css/components/a.css", "@layer components{.a{}}"), ("css/components/b.css", other), ("css/components/c.css", "@layer components{.c{}}")]);

        css.Should().Contain("@layer components{.a{}}" + other + "@layer components{.c{}}");
    }

    [Test]
    public void Hash_IsTheBase64Sha256OfTheUtf8Text()
    {
        // printf '%s' 'a{}' | openssl dgst -sha256 -binary | base64
        StylesheetBundler.Hash("a{}").Should().Be("X1RutGBrXCt9KkSaXMK7tHftWiRscFHOhxsS8tv8hBk=");
    }

    [Test]
    [Arguments("/* c */ a  {\n  color : red ;\n}\n", "a{color :red}")]
    [Arguments("a :hover, b > c ~ d { x: 1 }", "a :hover,b>c~d{x:1}")]
    [Arguments("a{width:calc(1px + 2px - 3px)}", "a{width:calc(1px + 2px - 3px)}")]
    [Arguments("a::after{content:\"/* kept */  { ; }\"}", "a::after{content:\"/* kept */  { ; }\"}")]
    [Arguments("a::after{content:'it\\'s  \\\\'}", "a::after{content:'it\\'s  \\\\'}")]
    [Arguments("@container (width >= 40rem) { a{} }", "@container (width>= 40rem){a{}}")]
    [Arguments("a/**/b{}", "a b{}")]
    [Arguments("a{b:c;;}", "a{b:c;}")]
    [Arguments("a{margin:0.5rem 0 -0.5rem 10.5rem;color:oklch(0.5 0.13 0 / 0.1)}", "a{margin:.5rem 0 -0.5rem 10.5rem;color:oklch(.5 .13 0 / .1)}")]
    [Arguments("a{content:\"0.5;}\";}", "a{content:\"0.5;}\"}")]
    [Arguments("a.b0.c{} a:is(.d, #e-0.f){}", "a.b0.c{}a:is(.d,#e-0.f){}")]
    [Arguments("@media screen and (color) { a{} }", "@media screen and (color){a{}}")]
    public void Minify_Css_RemovesOnlyInsignificantWhitespaceAndComments(string css, string expected)
    {
        CssMinifier.Minify(css).Should().Be(expected);
    }
}
