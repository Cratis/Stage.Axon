// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Semantics;
using Cratis.Stage.Contracts.Rendering;

namespace Cratis.Stage.Rendering.Axon.Sdk;

internal static class ScopeSelection
{
    internal static IReadOnlyList<LocatedSemanticSlice> Select(ArtifactRenderRequest request) =>
        [.. Locate(request.Model.Application).Where(slice => new[] { request.Scope }.Concat(request.AdditionalScopes).Any(scope => Matches(scope, slice)))];

    /// <summary>Gets the modules and features a request selects directly (the scope itself, its containers and descendants), whether or not they hold slices.</summary>
    /// <param name="request">The render request.</param>
    /// <returns>The selected containers.</returns>
    internal static IReadOnlyList<SelectedContainer> SelectedContainers(ArtifactRenderRequest request)
    {
        var scopes = new[] { request.Scope }.Concat(request.AdditionalScopes).ToArray();
        var containers = new List<SelectedContainer>();
        foreach (var module in request.Model.Application.Modules)
        {
            var moduleSelected = scopes.Any(scope => SelectsModule(scope, module));
            containers.AddRange(module.Features.SelectMany(feature => Walk(module, feature, [], chain => moduleSelected || scopes.Any(scope => SelectsFeature(scope, chain)))));
            if (moduleSelected) containers.Add(Container(module, module.Id, module.Provides));
        }

        foreach (var located in Select(request)) containers.AddRange(Containers(located));
        return [.. containers.DistinctBy(container => container.Id)];
    }

    internal static IEnumerable<SelectedContainer> Containers(LocatedSemanticSlice located) =>
        new[] { Container(located.Module, located.Module.Id, located.Module.Provides) }
            .Concat(located.Features.Select(feature => Container(located.Module, feature.Id, feature.Provides)));

    internal static bool Exists(ArtifactRenderRequest request, ArtifactRenderScope scope) => scope.Kind switch
    {
        ArtifactRenderScopeKind.Application => scope.Artifact == request.Model.Application.Id,
        ArtifactRenderScopeKind.Module => ModuleExists(request.Model.Application, scope),
        ArtifactRenderScopeKind.Feature => FeatureExists(request.Model.Application, scope),
        ArtifactRenderScopeKind.Slice => SliceExists(request.Model.Application, scope),
        _ => false
    };

    internal static IEnumerable<LocatedSemanticSlice> Locate(SemanticApplication application) =>
        application.Modules.SelectMany(module => module.Features.SelectMany(feature => Locate(module, feature, [], [module.Name])));

    static bool ModuleExists(SemanticApplication application, ArtifactRenderScope scope) =>
        application.Modules.Any(module => module.Id == scope.Artifact);

    static bool FeatureExists(SemanticApplication application, ArtifactRenderScope scope) =>
        application.Modules.SelectMany(module => module.Features).SelectMany(Features).Any(feature => feature.Id == scope.Artifact);

    static bool SliceExists(SemanticApplication application, ArtifactRenderScope scope) =>
        Locate(application).Any(slice => slice.Slice.Id == scope.Artifact);

    static IEnumerable<SemanticFeature> Features(SemanticFeature feature) =>
        new[] { feature }.Concat(feature.Features.SelectMany(Features));

    static bool Matches(ArtifactRenderScope scope, LocatedSemanticSlice slice) => scope.Kind switch
    {
        ArtifactRenderScopeKind.Application => true,
        ArtifactRenderScopeKind.Module => slice.Module.Id == scope.Artifact,
        ArtifactRenderScopeKind.Feature => slice.Features.Any(feature => feature.Id == scope.Artifact),
        ArtifactRenderScopeKind.Slice => slice.Slice.Id == scope.Artifact,
        _ => false
    };

    static SelectedContainer Container(SemanticModule module, SemanticId id, ImmutableArray<SemanticProvidedValue> provides) => new(module, id, !provides.IsDefaultOrEmpty);

    static bool SelectsModule(ArtifactRenderScope scope, SemanticModule module) =>
        scope.Kind is ArtifactRenderScopeKind.Application || (scope.Kind is ArtifactRenderScopeKind.Module && scope.Artifact == module.Id);

    static bool SelectsFeature(ArtifactRenderScope scope, IReadOnlyList<SemanticFeature> chain) =>
        scope.Kind is ArtifactRenderScopeKind.Feature && chain.Any(item => item.Id == scope.Artifact);

    static IEnumerable<SelectedContainer> Walk(SemanticModule module, SemanticFeature feature, IReadOnlyList<SemanticFeature> ancestors, Func<IReadOnlyList<SemanticFeature>, bool> selected)
    {
        SemanticFeature[] chain = [.. ancestors, feature];
        var own = selected(chain)
            ? chain.Select(item => Container(module, item.Id, item.Provides)).Prepend(Container(module, module.Id, module.Provides))
            : [];
        return own.Concat(feature.Features.SelectMany(child => Walk(module, child, chain, selected)));
    }

    static IEnumerable<LocatedSemanticSlice> Locate(SemanticModule module, SemanticFeature feature, IReadOnlyList<SemanticFeature> ancestors, IReadOnlyList<string> path)
    {
        SemanticFeature[] features = [.. ancestors, feature];
        string[] featurePath = [.. path, feature.Name];
        return feature.Slices.Select(slice => new LocatedSemanticSlice(module, features, slice, [.. featurePath, slice.Name]))
            .Concat(feature.Features.SelectMany(child => Locate(module, child, features, featurePath)));
    }
}

/// <summary>A module or feature selected by the render scope.</summary>
/// <param name="Module">The owning module.</param>
/// <param name="Id">The module or feature identifier.</param>
/// <param name="HasProvides">Whether the container declares provided context values.</param>
internal sealed record SelectedContainer(SemanticModule Module, SemanticId Id, bool HasProvides);
