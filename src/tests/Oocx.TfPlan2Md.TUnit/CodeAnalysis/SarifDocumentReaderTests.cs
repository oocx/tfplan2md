using System;
using System.Collections.Generic;
using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.CodeAnalysis;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.CodeAnalysis;

/// <summary>
/// Tests for SARIF document parsing.
/// Related feature: docs/features/056-static-analysis-integration/test-plan.md.
/// </summary>
public class SarifDocumentReaderTests
{
    /// <summary>
    /// Verifies documents without runs throw <see cref="JsonException"/> as structurally invalid SARIF.
    /// </summary>
    [Test]
    public void Parse_MissingRuns_ThrowsJsonException()
    {
        using var document = JsonDocument.Parse("{\"version\":\"2.1.0\"}");

        Action act = () => SarifDocumentReader.Parse(document.RootElement);

        act.Should().Throw<JsonException>();
    }

    /// <summary>
    /// Verifies empty JSON objects throw <see cref="JsonException"/>.
    /// </summary>
    [Test]
    public void Parse_EmptyObject_ThrowsJsonException()
    {
        using var document = JsonDocument.Parse("{}");

        Action act = () => SarifDocumentReader.Parse(document.RootElement);

        act.Should().Throw<JsonException>();
    }

    /// <summary>
    /// Verifies non-object root values throw <see cref="JsonException"/>.
    /// </summary>
    [Test]
    public void Parse_NonObjectRoot_ThrowsJsonException()
    {
        using var document = JsonDocument.Parse("[]");

        Action act = () => SarifDocumentReader.Parse(document.RootElement);

        act.Should().Throw<JsonException>();
    }

    /// <summary>
    /// Verifies non-array runs values throw <see cref="JsonException"/>.
    /// </summary>
    [Test]
    public void Parse_NonArrayRuns_ThrowsJsonException()
    {
        using var document = JsonDocument.Parse("{\"version\":\"2.1.0\",\"runs\":{}}");

        Action act = () => SarifDocumentReader.Parse(document.RootElement);

        act.Should().Throw<JsonException>();
    }

    /// <summary>
    /// Verifies valid SARIF documents with an empty runs array return an empty model.
    /// </summary>
    [Test]
    public void Parse_EmptyRunsArray_ReturnsEmptyModel()
    {
        using var document = JsonDocument.Parse("{\"version\":\"2.1.0\",\"runs\":[]}");

        var model = SarifDocumentReader.Parse(document.RootElement);

        model.Tools.Should().BeEmpty();
        model.Findings.Should().BeEmpty();
    }

    /// <summary>
    /// Verifies runs are parsed into tools and findings.
    /// </summary>
    [Test]
    public void Parse_WithRuns_CollectsToolsAndFindings()
    {
        using var document = JsonDocument.Parse("""
        {
          "runs": [
            {
              "tool": {
                "driver": {
                  "name": "Checkov",
                  "semanticVersion": "3.2.10",
                  "rules": [
                    {
                      "id": "CKV_1",
                      "helpUri": "https://example.com/rule"
                    }
                  ]
                }
              },
              "results": [
                {
                  "ruleId": "CKV_1",
                  "level": "error",
                  "message": {
                    "text": "Bucket is public"
                  }
                }
              ]
            }
          ]
        }
        """);

        var model = SarifDocumentReader.Parse(document.RootElement);

        model.Tools.Should().ContainSingle();
        model.Tools[0].Name.Should().Be("Checkov");
        model.Tools[0].Version.Should().Be("3.2.10");
        model.Findings.Should().ContainSingle();
        model.Findings[0].RuleId.Should().Be("CKV_1");
        model.Findings[0].Message.Should().Be("Bucket is public");
    }

    /// <summary>
    /// Verifies results omitting level inherit rule defaultConfiguration.level by ruleIndex.
    /// </summary>
    [Test]
    public void Parse_ResultOmittingLevel_InheritsRuleDefaultLevelByRuleIndex()
    {
        using var document = JsonDocument.Parse("""
        {
          "version": "2.1.0",
          "runs": [
            {
              "tool": {
                "driver": {
                  "name": "Checkov",
                  "rules": [
                    {
                      "id": "CKV_1",
                      "defaultConfiguration": {
                        "level": "error"
                      }
                    }
                  ]
                }
              },
              "results": [
                {
                  "ruleIndex": 0,
                  "message": {
                    "text": "Finding without explicit result level"
                  }
                }
              ]
            }
          ]
        }
        """);

        var model = SarifDocumentReader.Parse(document.RootElement);

        model.Findings.Should().ContainSingle();
        model.Findings[0].Level.Should().Be("error");
        SeverityMapper.DeriveSeverity(model.Findings[0]).Should().Be(CodeAnalysisSeverity.High);
    }

    /// <summary>
    /// Verifies results omitting level inherit rule defaultConfiguration.level by ruleId.
    /// </summary>
    [Test]
    public void Parse_ResultOmittingLevel_InheritsRuleDefaultLevelByRuleId()
    {
        using var document = JsonDocument.Parse("""
        {
          "version": "2.1.0",
          "runs": [
            {
              "tool": {
                "driver": {
                  "name": "Checkov",
                  "rules": [
                    {
                      "id": "CKV_2",
                      "defaultConfiguration": {
                        "level": "warning"
                      }
                    }
                  ]
                }
              },
              "results": [
                {
                  "ruleId": "CKV_2",
                  "message": {
                    "text": "Finding matching by ruleId"
                  }
                }
              ]
            }
          ]
        }
        """);

        var model = SarifDocumentReader.Parse(document.RootElement);

        model.Findings.Should().ContainSingle();
        model.Findings[0].Level.Should().Be("warning");
        SeverityMapper.DeriveSeverity(model.Findings[0]).Should().Be(CodeAnalysisSeverity.Medium);
    }

    /// <summary>
    /// Verifies explicit result.level overrides rule defaultConfiguration.level.
    /// </summary>
    [Test]
    public void Parse_ResultWithExplicitLevel_OverridesRuleDefaultLevel()
    {
        using var document = JsonDocument.Parse("""
        {
          "version": "2.1.0",
          "runs": [
            {
              "tool": {
                "driver": {
                  "name": "Checkov",
                  "rules": [
                    {
                      "id": "CKV_3",
                      "defaultConfiguration": {
                        "level": "error"
                      }
                    }
                  ]
                }
              },
              "results": [
                {
                  "ruleIndex": 0,
                  "ruleId": "CKV_3",
                  "level": "note",
                  "message": {
                    "text": "Explicitly downgraded finding"
                  }
                }
              ]
            }
          ]
        }
        """);

        var model = SarifDocumentReader.Parse(document.RootElement);

        model.Findings.Should().ContainSingle();
        model.Findings[0].Level.Should().Be("note");
        SeverityMapper.DeriveSeverity(model.Findings[0]).Should().Be(CodeAnalysisSeverity.Low);
    }
}
