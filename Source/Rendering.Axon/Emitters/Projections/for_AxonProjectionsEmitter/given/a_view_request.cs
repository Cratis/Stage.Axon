// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using Cratis.Screenplay.Semantics;
using Cratis.Specifications;
using Cratis.Stage.Contracts.Rendering;
using Cratis.Stage.Contracts.Semantics;
using Cratis.Stage.Rendering.Axon.Sdk;

namespace Cratis.Stage.Rendering.Axon.Emitters.Projections.for_AxonProjectionsEmitter.given;

public class a_view_request : Specification
{
    protected ArtifactRenderRequest _request;

    protected SemanticId ReadModelId(string name) => ScopeSelection.Select(_request).SelectMany(slice => slice.Slice.ReadModels).Single(model => model.Name == name).Id;

    protected SemanticId QueryId(string name) => ScopeSelection.Select(_request).SelectMany(slice => slice.Slice.Queries).Single(query => query.Name == name).Id;

    protected static string Text(PlannedArtifact artifact) => Encoding.UTF8.GetString(artifact.Bytes.AsSpan());

    protected static string Root([CallerFilePath] string path = "")
    {
        var directory = Directory.GetParent(path);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Stage.Axon.slnx"))) directory = directory.Parent;
        return directory!.FullName;
    }

    protected SemanticApplication UpdateSlice(SemanticId id, Func<SemanticSlice, SemanticSlice> update)
    {
        var application = _request.Model.Application;
        return application with { Modules = [.. application.Modules.Select(module => module with { Features = [.. module.Features.Select(UpdateFeature)] })] };

        SemanticFeature UpdateFeature(SemanticFeature feature) => feature with
        {
            Features = [.. feature.Features.Select(UpdateFeature)],
            Slices = [.. feature.Slices.Select(slice => slice.Id == id ? update(slice) : slice)]
        };
    }

    async Task Establish()
    {
        var model = await SemanticModelLoader.LoadFromPathAsync(Path.Combine(Root(), "Corpus", "axon-samples", "views"), null, "AxonViews");
        _request = new(model.Model, model.Plan, AxonRendering.CreateProfile(), new(ArtifactRenderScopeKind.Application, model.Model.Application.Id))
        {
            ImplementationRequirements = model.ImplementationRequirements,
            ImplementationContents = model.ImplementationContents
        };
    }
}
