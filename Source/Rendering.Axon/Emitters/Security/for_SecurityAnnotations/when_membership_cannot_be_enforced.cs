// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Specifications;
using Cratis.Stage.Rendering.Axon.Java;
using Cratis.Stage.Rendering.Axon.Sdk;
using Xunit;

namespace Cratis.Stage.Rendering.Axon.Emitters.Security.for_SecurityAnnotations;

public class when_membership_cannot_be_enforced : for_AxonArtifactRenderPlanner.given.an_axon_request
{
    [Theory]
    [InlineData("group")]
    [InlineData("negated group")]
    [InlineData("inherited role")]
    void should_deny_membership_policies_at_the_endpoint_and_handler(string membership)
    {
        var inherited = membership == "inherited role";
        SemanticPolicyCondition condition = membership switch
        {
            "group" => new SemanticGroupCondition("Finance"),
            "negated group" => new SemanticNotPolicyCondition(new SemanticGroupCondition("Finance")),
            _ => new SemanticRoleCondition("Member")
        };
        var application = request.Model.Application with
        {
            Policies = [.. request.Model.Application.Policies, new("Membership", condition)],
            Roles = inherited ? [new("Member", [], false), new("Maintainer", ["Member"], false)] : [],
            Groups = inherited ? [] : [new("Finance")]
        };
        var model = inherited ? ExecutableSemanticModel.Create(LanguageVersion.V78, SemanticVersion.V78, application)
            : ExecutableSemanticModel.Create(LanguageVersion.V80, SemanticVersion.V80, application);
        var context = new AxonEmissionContext(request with { Model = model }, new(request.Profile));
        var owner = ScopeSelection.Select(request).SelectMany(located => located.Slice.Commands).First().Id;
        var policy = new SemanticPolicyReference("Membership");

        SecurityAnnotations.For(context, policy, owner).ShouldEqual("@PreAuthorize(\"denyAll()\")");
        SecurityAnnotations.ForHandler(context, policy, owner, new JavaCodeBuilder("example")).ShouldEqual("@Secured({})");
        context.Degradation.UnsupportedConstructs.Where(diagnostic => diagnostic.Artifact == owner).Select(diagnostic => diagnostic.Code).ShouldContain("STAGE-AXON-AUTHORIZATION");
    }
}
