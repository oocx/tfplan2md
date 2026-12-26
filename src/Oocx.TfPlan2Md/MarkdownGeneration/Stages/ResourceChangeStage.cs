using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.MarkdownGeneration.Summaries;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Helpers;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Stages;

/// <summary>
/// Default implementation of the resource-change construction stage.
/// Related feature: docs/features/110-refactoring-opportunities/specification.md.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Maintainability",
    "CA1506:Avoid excessive class coupling",
    Justification = "This stage is the translation boundary from parsed Terraform resources into report models during the staged pipeline extraction.")]
internal sealed partial class ResourceChangeStage : IResourceChangeStage
{
    /// <summary>
    /// Terraform action value for create operations.
    /// </summary>
    private const string CreateAction = TerraformActions.Create;

    /// <summary>
    /// Terraform action value for delete operations.
    /// </summary>
    private const string DeleteAction = TerraformActions.Delete;

    /// <summary>
    /// Terraform action value for update operations.
    /// </summary>
    private const string UpdateAction = TerraformActions.Update;

    /// <summary>
    /// Terraform action value for read operations.
    /// </summary>
    private const string ReadAction = TerraformActions.Read;

    /// <summary>
    /// Terraform action value for forget operations.
    /// </summary>
    private const string ForgetAction = TerraformActions.Forget;

    /// <summary>
    /// Terraform action value for ephemeral open operations.
    /// </summary>
    private const string OpenAction = TerraformActions.Open;

    /// <summary>
    /// Terraform action value for replace operations.
    /// </summary>
    private const string ReplaceAction = TerraformActions.Replace;

    /// <summary>
    /// Terraform action value for unknown operations.
    /// </summary>
    private const string UnknownAction = TerraformActions.Unknown;

    /// <summary>
    /// Terraform action value for no-op operations.
    /// </summary>
    private const string NoOpAction = TerraformActions.NoOp;

    /// <summary>
    /// Display value used when sensitive values are masked.
    /// </summary>
    private const string SensitiveMask = "(sensitive)";

    /// <summary>
    /// An empty sensitivity map, used to read the marks of one side only.
    /// </summary>
    private static readonly Dictionary<AttributePath, string?> NoMarks = [];

    /// <summary>
    /// Root identity and provider settings that do not establish meaningful imported state.
    /// </summary>
    private static readonly ImmutableHashSet<string> ImportStateHousekeepingRootPaths =
        ImmutableHashSet.Create(
            StringComparer.OrdinalIgnoreCase,
            "id",
            "api_version",
            "url",
            "ignore_missing_property");

    /// <summary>
    /// Strategy used to build resource summaries.
    /// </summary>
    private readonly IResourceSummaryBuilder _summaryBuilder;

    /// <summary>
    /// Indicates whether sensitive values should be shown in clear text.
    /// </summary>
    private readonly bool _showSensitive;

    /// <summary>
    /// Indicates whether unchanged attributes should be retained.
    /// </summary>
    private readonly bool _showUnchangedValues;

    /// <summary>
    /// Registry of provider-specific view model factories.
    /// </summary>
    private readonly IResourceViewModelFactoryRegistry _viewModelFactoryRegistry;

    /// <summary>
    /// Principal mapper used by provider-specific factories.
    /// </summary>
    private readonly IPrincipalMapper _principalMapper;

    /// <summary>
    /// Optional registry of icon providers used by provider-specific factories.
    /// </summary>
    private readonly IconProviderRegistry? _iconProviderRegistry;

    /// <summary>
    /// Optional registry of value formatters used when classifying large values.
    /// </summary>
    private readonly ValueFormatterRegistry? _valueFormatterRegistry;

    /// <summary>
    /// Ordered generic resource identity paths configured for this report.
    /// </summary>
    private readonly ImmutableArray<string> _summaryNameAttributes;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResourceChangeStage"/> class.
    /// </summary>
    /// <param name="summaryBuilder">Strategy used to build summaries.</param>
    /// <param name="showSensitive">Whether sensitive values should be shown.</param>
    /// <param name="showUnchangedValues">Whether unchanged attributes should be retained.</param>
    /// <param name="viewModelFactoryRegistry">Registry of provider-specific view model factories.</param>
    /// <param name="principalMapper">Mapper for Azure principal display names.</param>
    /// <param name="iconProviderRegistry">Optional icon provider registry.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <param name="summaryNameAttributes">Ordered generic resource identity paths for this report.</param>
    internal ResourceChangeStage(
        IResourceSummaryBuilder summaryBuilder,
        bool showSensitive,
        bool showUnchangedValues,
        IResourceViewModelFactoryRegistry viewModelFactoryRegistry,
        IPrincipalMapper principalMapper,
        IconProviderRegistry? iconProviderRegistry,
        ValueFormatterRegistry? valueFormatterRegistry = null,
        ImmutableArray<string> summaryNameAttributes = default)
    {
        _summaryBuilder = summaryBuilder;
        _showSensitive = showSensitive;
        _showUnchangedValues = showUnchangedValues;
        _viewModelFactoryRegistry = viewModelFactoryRegistry;
        _principalMapper = principalMapper;
        _iconProviderRegistry = iconProviderRegistry;
        _valueFormatterRegistry = valueFormatterRegistry;
        _summaryNameAttributes = summaryNameAttributes;
    }

    /// <inheritdoc />
    public IReadOnlyList<ResourceChangeModel> Build(
        TerraformPlan plan,
        IReadOnlyDictionary<(string Address, string Attribute), IReadOnlyList<string>>? preBuiltReferenceIndex = null)
    {
        var configurationReferenceIndex = preBuiltReferenceIndex
            ?? ConfigurationReferenceResolver.BuildReferenceIndex(plan.Configuration);
        var configurationReferencesByAddress = configurationReferenceIndex
            .GroupBy(e => e.Key.Address, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.ToDictionary(e => e.Key.Attribute, e => e.Value, StringComparer.OrdinalIgnoreCase),
                StringComparer.OrdinalIgnoreCase);

        var nestedReferencesByAddress = ConfigurationReferenceResolver.BuildNestedBlockReferenceIndex(plan.Configuration);
        return plan.ResourceChanges
            .Select(resourceChange => BuildResourceChangeModel(resourceChange, configurationReferencesByAddress, nestedReferencesByAddress))
            .ToList();
    }

    /// <summary>
    /// Builds a view model for a single resource change.
    /// </summary>
    /// <param name="resourceChange">The Terraform resource change.</param>
    /// <param name="configurationReferencesByAddress">Configuration references grouped by normalized resource address.</param>
    /// <param name="nestedReferencesByAddress">Nested-block configuration references grouped by resource address.</param>
    /// <returns>The resource change model for downstream report stages.</returns>
    private ResourceChangeModel BuildResourceChangeModel(
        ResourceChange resourceChange,
        IReadOnlyDictionary<string, Dictionary<string, IReadOnlyList<string>>> configurationReferencesByAddress,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>> nestedReferencesByAddress)
    {
        var action = DetermineAction(resourceChange.Change.Actions);
        var actionSymbol = GetActionSymbol(action);
        var normalizedAddress = NormalizeResourceAddressForReferenceLookup(resourceChange.Address);
        var configurationReferences = BuildConfigurationReferencesForResource(normalizedAddress, configurationReferencesByAddress);
        var hasWholeResourceUnknownAfterApply = AfterUnknownHelper.IsWholeResourceUnknownAfterApply(resourceChange.Change.AfterUnknown);
        var beforeSensitiveDict = JsonFlattener.ConvertToFlatPathDictionary(
            SensitiveJsonText.MarkWholeTexts(resourceChange.Change.Before, resourceChange.Change.BeforeSensitive));
        var afterSensitiveDict = JsonFlattener.ConvertToFlatPathDictionary(
            SensitiveJsonText.MarkWholeTexts(resourceChange.Change.After, resourceChange.Change.AfterSensitive));
        var attributeChanges = BuildAttributeChanges(
            resourceChange.Change,
            resourceChange.ProviderName,
            resourceChange.Type,
            configurationReferences,
            beforeSensitiveDict,
            afterSensitiveDict,
            out var namedElements);
        var (isImported, importId, importIdentityDetails, isImportUnknown) = ResolveImportMetadata(
            resourceChange.Change.Importing,
            beforeSensitiveDict,
            afterSensitiveDict,
            _showSensitive);
        var movedFromAddress = string.IsNullOrWhiteSpace(resourceChange.PreviousAddress) ? null : resourceChange.PreviousAddress;
        // Terraform can emit importing metadata together with a no-op action before apply for pending
        // import blocks. Treat imports as ready unless the plan exposes stronger evidence that the
        // import is unnecessary, otherwise the report overstates "already imported" warnings.
        // Any future "already imported" detection must rely on explicit Terraform metadata that
        // distinguishes stale import blocks from pending imports without guessing from no-op.
        // Related issue: docs/issues/123-already-imported-false-positive/analysis.md.
        var isImportAlreadyApplied = false;
        // Terraform emits previous_address on no-op actions for pending moves whose attribute values
        // already match; once recorded in state, previous_address is omitted from the plan.
        // Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 6).
        var isMoveAlreadyApplied = false;
        var summaryDisplayIdentity = ResourceDisplayIdentityResolver.Resolve(
            resourceChange.Type,
            action,
            resourceChange.Change.Before,
            resourceChange.Change.After,
            resourceChange.Change.AfterUnknown,
            resourceChange.Change.BeforeSensitive,
            resourceChange.Change.AfterSensitive,
            _showSensitive,
            _summaryNameAttributes);

        var model = new ResourceChangeModel
        {
            Address = resourceChange.Address,
            Deposed = string.IsNullOrWhiteSpace(resourceChange.Deposed) ? null : resourceChange.Deposed,
            ModuleAddress = resourceChange.ModuleAddress,
            Type = resourceChange.Type,
            Name = resourceChange.Name,
            ProviderName = resourceChange.ProviderName,
            Action = action,
            ActionSymbol = actionSymbol,
            AttributeChanges = attributeChanges,
            BeforeJson = resourceChange.Change.Before,
            AfterJson = resourceChange.Change.After,
            ShowSensitive = _showSensitive,
            BeforeSensitive = resourceChange.Change.BeforeSensitive,
            AfterSensitive = resourceChange.Change.AfterSensitive,
            AfterUnknown = resourceChange.Change.AfterUnknown,
            ReplacePaths = resourceChange.Change.ReplacePaths,
            ImportId = importId,
            IsImported = isImported,
            ImportIdentityDetails = importIdentityDetails,
            IsImportUnknown = isImportUnknown,
            IsImportedWithEmptyPriorState = isImported
                && !MeaningfulStateWalker.HasMeaningfulState(resourceChange.Change.Before, ImportStateHousekeepingRootPaths),
            MovedFromAddress = movedFromAddress,
            IsImportAlreadyApplied = isImportAlreadyApplied,
            IsMoveAlreadyApplied = isMoveAlreadyApplied,
            HasWholeResourceUnknownAfterApply = hasWholeResourceUnknownAfterApply,
            ConfigurationReferences = configurationReferences,
            SummaryDisplayIdentityPath = summaryDisplayIdentity?.Path,
            SummaryDisplayIdentity = summaryDisplayIdentity?.Value,
            UsesGenericDisplayIdentityPolicy = !ResourceSummaryMappings.IsExplicitlyMapped(resourceChange.Type),
            ResourceChange = resourceChange,
            NamedElements = namedElements
        };

        ResourceValueFormatters.Bind(model, _valueFormatterRegistry);

        if (nestedReferencesByAddress.TryGetValue(normalizedAddress, out var nestedReferences))
        {
            model.NestedConfigurationReferences = nestedReferences;
        }

        if (_viewModelFactoryRegistry.TryGetFactory(resourceChange.Type, out var factory) && factory is not null)
        {
            factory.ApplyViewModel(new ApplyViewModelContext(
                model,
                resourceChange,
                action,
                attributeChanges,
                _principalMapper,
                _iconProviderRegistry,
                _showSensitive,
                _valueFormatterRegistry));
        }

        if (string.IsNullOrWhiteSpace(model.Summary))
        {
            model.Summary = _summaryBuilder.BuildSummary(model);
        }

        if (string.IsNullOrWhiteSpace(model.ChangedAttributesSummary))
        {
            model.ChangedAttributesSummary = ResourceSummaryHtmlBuilder.BuildChangedAttributesSummary(model);
        }

        model.TagsBadges = ResourceSummaryHtmlBuilder.BuildTagsBadges(model);

        if (string.IsNullOrWhiteSpace(model.SummaryHtml))
        {
            ResourceSummaryHtmlBuilder.ApplyDefault(model);
        }

        return model;
    }

    /// <summary>
    /// Builds attribute changes for a resource.
    /// </summary>
    /// <param name="change">The Terraform change payload.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="resourceType">The Terraform resource type used by provider formatter matching.</param>
    /// <param name="configurationReferences">Configuration references grouped by top-level attribute.</param>
    /// <param name="beforeSensitiveDict">Flattened before-state sensitivity marks.</param>
    /// <param name="afterSensitiveDict">Flattened after-state sensitivity marks.</param>
    /// <param name="elements">The elements of name-matched lists (docs/features/158-name-matched-object-lists/design.md).</param>
    /// <returns>The attribute changes prepared for rendering.</returns>
    private List<AttributeChangeModel> BuildAttributeChanges(
        Change change,
        string providerName,
        string resourceType,
        IReadOnlyDictionary<string, IReadOnlyList<string>> configurationReferences,
        Dictionary<AttributePath, string?> beforeSensitiveDict,
        Dictionary<AttributePath, string?> afterSensitiveDict,
        out IReadOnlyList<NamedElementModel> elements)
    {
        var alignment = NamedListAlignment.Build(change.Before, change.After, change.BeforeSensitive, change.AfterSensitive, change.AfterUnknown);
        var beforeDict = alignment.BeforeByPath;
        var afterDict = alignment.AfterByPath;

        var collections = PrimitiveCollectionDiffer.Detect(change.Before, change.After, alignment);
        var orderChanges = alignment.OrderChangesByPath.ToDictionary(order => order.ListPath);
        var allKeys = beforeDict.Keys.Union(afterDict.Keys)
            .Where(key => !IsUnderCollection(key, collections))
            .Union(collections.Keys)
            .Union(orderChanges.Keys)
            .Order(AttributePathComparer.Instance);
        var changes = new List<AttributeChangeModel>();
        elements = alignment.Elements;

        foreach (var key in allKeys)
        {
            if (orderChanges.TryGetValue(key, out var orderChange))
            {
                changes.Add(BuildOrderRow(alignment, orderChange));
                continue;
            }

            if (collections.TryGetValue(key, out var detected))
            {
                var collectionRow = BuildCollectionAttribute(
                    change, providerName, resourceType, configurationReferences, detected, beforeSensitiveDict, afterSensitiveDict);
                if (collectionRow is not null)
                {
                    var collectionSourcePath = (detected.AfterPath ?? detected.BeforePath ?? key).FormatDisplay();
                    changes.Add(WithElement(alignment, collectionRow, key, collectionSourcePath));
                }

                continue;
            }

            var row = BuildScalarAttribute(change, providerName, resourceType, configurationReferences, alignment, key, beforeSensitiveDict, afterSensitiveDict);
            if (row is not null)
            {
                changes.Add(row);
            }
        }

        return changes;
    }

    /// <summary>
    /// Builds the row of one scalar leaf path. Sensitivity is read per side with that side's indexed path, and
    /// <c>after_unknown</c> with the after-side indexed path (docs/adr-012-name-keyed-attribute-paths.md).
    /// </summary>
    /// <returns>The row, or <c>null</c> when the value is unchanged and unchanged values are hidden.</returns>
    private AttributeChangeModel? BuildScalarAttribute(
        Change change,
        string providerName,
        string resourceType,
        IReadOnlyDictionary<string, IReadOnlyList<string>> configurationReferences,
        NamedListAlignment alignment,
        AttributePath key,
        Dictionary<AttributePath, string?> beforeSensitiveDict,
        Dictionary<AttributePath, string?> afterSensitiveDict)
    {
        var hasBefore = alignment.BeforeByPath.TryGetValue(key, out var beforeEntry);
        var hasAfter = alignment.AfterByPath.TryGetValue(key, out var afterEntry);
        var beforeValue = beforeEntry.Value;
        var afterValue = afterEntry.Value;
        var beforePath = hasBefore ? beforeEntry.SourcePath : alignment.ToSourcePath(key, afterSide: false);
        var afterPath = hasAfter ? afterEntry.SourcePath : alignment.ToSourcePath(key, afterSide: true);
        var sourcePath = afterPath ?? beforePath ?? key;
        var sourcePathDisplay = sourcePath.FormatDisplay();

        var hidden = SensitivityHelper.HiddenSides(
            SensitivityHelper.IsSensitiveAttribute(beforePath, null, beforeSensitiveDict, NoMarks),
            SensitivityHelper.IsSensitiveAttribute(null, afterPath, NoMarks, afterSensitiveDict),
            beforeValue is not null,
            afterValue is not null);
        var isSensitive = hidden.Before || hidden.After;
        var valuesEqual = AreScalarEntriesEqual(hasBefore, beforeEntry, hasAfter, afterEntry);
        var (beforeDisplay, afterDisplay) = ResolveScalarDisplayValues(
            _showSensitive ? (false, false) : hidden,
            valuesEqual,
            hasBefore,
            beforeEntry,
            hasAfter,
            afterEntry);

        var isNullToValue = hasBefore && beforeValue is null && hasAfter && afterValue is not null
            && !AfterUnknownHelper.IsAttributeUnknownAfterApply(change.AfterUnknown, afterPath);

        ApplyComputedKnownAfterApplyOverride(
            change,
            configurationReferences,
            key,
            afterPath,
            hidden,
            ref beforeDisplay,
            ref afterDisplay,
            ref valuesEqual);

        if (!_showUnchangedValues && valuesEqual)
        {
            return null;
        }

        var largeness = ClassifyLargeness(
            [beforeDisplay, afterDisplay],
            providerName,
            resourceType,
            static (path, _) => path,
            sourcePathDisplay,
            static value => value);

        return WithElement(alignment, new AttributeChangeModel
        {
            Name = key.FormatDisplay(),
            Before = beforeDisplay,
            After = afterDisplay,
            IsSensitive = isSensitive,
            IsLarge = largeness.IsLarge,
            HasCompactDisplay = largeness.HasCompactDisplay,
            IsUnchanged = valuesEqual,
            IsNullToValue = isNullToValue,
            Kinds = (hasBefore ? beforeEntry.Kind : JsonValueKind.Undefined, hasAfter ? afterEntry.Kind : JsonValueKind.Undefined)
        }, key, sourcePathDisplay);
    }

    /// <summary>
    /// Determines whether a value needs the dedicated large-value renderer.
    /// A provider formatter is consulted before deciding whether a large raw identifier needs a
    /// dedicated block. A mapped identifier has a concise display value, regardless of raw length.
    /// </summary>
    private bool IsLargeUnresolvedValue(string? value, string providerName, string resourceType, string attributeName)
    {
        return MarkdownHelpers.IsLargeValue(value, providerName, resourceType, attributeName, _valueFormatterRegistry);
    }

    /// <summary>
    /// Classifies a row's values as large and decides whether the row also gets a compact table row.
    /// </summary>
    /// <remarks>
    /// A row is large when a multi-line value or an unresolved long single-line value exists. A row whose long values
    /// are single-line identifiers, at least one of which resolves to a display value of at most the large-value
    /// threshold (for example a mapped Azure DevOps descriptor), is large and has a compact display: the attribute
    /// table shows the display values and <c>Large values</c> shows the full formatted values. A long value that
    /// resolves without a display value (for example a formatted resource ID) keeps rendering inline as before.
    /// Related feature: docs/features/163-complete-attribute-rendering/specification.md (F2).
    /// </remarks>
    /// <typeparam name="T">The value item type.</typeparam>
    /// <param name="items">The values (or elements) of the row.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="resourceType">The Terraform resource type.</param>
    /// <param name="pathOf">Returns the formatter path of an item from the row's source path.</param>
    /// <param name="sourcePath">The row's source path.</param>
    /// <param name="valueOf">Returns the value of an item.</param>
    /// <returns>Whether the row is large and whether it has a compact display.</returns>
    private (bool IsLarge, bool HasCompactDisplay) ClassifyLargeness<T>(
        IEnumerable<T> items,
        string providerName,
        string resourceType,
        Func<string, T, string> pathOf,
        string sourcePath,
        Func<T, string?> valueOf)
    {
        var isLarge = false;
        var hasDisplayValue = false;
        var hasMultiLine = false;
        foreach (var item in items)
        {
            var value = valueOf(item);
            if (!MarkdownHelpers.IsLargeValue(value, providerName))
            {
                continue;
            }

            if (value!.Contains('\n', StringComparison.Ordinal) || value.Contains('\r', StringComparison.Ordinal))
            {
                hasMultiLine = true;
                isLarge = true;
                continue;
            }

            var path = pathOf(sourcePath, item);
            var display = MarkdownHelpers.TryGetCompactDisplayValue(value, providerName, resourceType, path, _valueFormatterRegistry);
            if (Identity.IdentityMarkers.ContainsAny(display))
            {
                // With identity resolution a resolved long value is not large: the cell shows the name and the legend
                // the identifier (feature 147, feature 163 F2 interplay). A row that is large for another value still
                // gets its compact row.
                hasDisplayValue = true;
                continue;
            }

            if (display is not null)
            {
                hasDisplayValue = true;
                isLarge = true;
            }
            else if (IsLargeUnresolvedValue(value, providerName, resourceType, path))
            {
                isLarge = true;
            }
        }

        return (isLarge, hasDisplayValue && !hasMultiLine);
    }

}
