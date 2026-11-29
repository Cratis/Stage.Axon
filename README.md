# Stage.Axon

The Axon Framework JVM render target for Cratis Stage. It plans Java applications from Screenplay executable semantic models using the published `Cratis.Stage.Contracts` 5.11.0 package. The planner, embedded Java templates, and native verification harness retain their history from Cratis/Stage. This repository does not contain the Stage engine.

`Source/Rendering.Conformance` is a vendored, Contracts-only conformance helper until it is published separately. The verification corpus renders 32 applications: 15 live blueprints, three samples, four individual view models and their combined application, seven verification fixtures and two Axon samples (see [the harness guide](Source/Rendering.Axon.Verification/README.md)). Their models remain the behavioral input contract.

The `sample-custom-packages` application composes four retained local documents with six documents from `Cratis.Screenplay.CanonicalCorpus` 7.1.0: the Tracking feature and its five slices (`add-comment-slice`, `close-work-item-slice`, `rename-work-item-slice`, `work-item-comments-slice`, `work-item-details-slice`). Each is selected from `ScreenCompositionCorpus.V1.SourceForms.Single(form => form.Name == "folder")` by its public stable key, and its exact package bytes are written into a disposable input directory; a missing, duplicate, path-mismatched or empty document, or a document that would shadow a local copy, fails without a fallback. Every other corpus input and all 23 application names remain unchanged. The package is a verification dependency only, with no production renderer dependency. [`Corpus/README.md`](Corpus/README.md) records the package-sourced documents and why every other vendored model is retained.

The renderer ships as the experimental NuGet package `Cratis.Stage.Rendering.Axon` (0.x) when PRs labelled `major`/`minor`/`patch` merge to main. Generated apps depend on `io.cratis:stage-axon-runtime` from Maven Central, pinned to the renderer's version and published from the same release. `Cratis.Stage.Contracts` and `Cratis.Screenplay` follow the CLI's `StageVersion` and `ScreenplayVersion` (one-line pins in `Directory.Packages.props`). The required `cli-version-guard.mjs` check runs in build and publish: a pin may lead CLI main (including a coordinated major, with a warning that the CLI bump is owed) but never lag it, and a pin behind it fails and names the one-line bump. Fetch failures fail closed; `CLI_PACKAGES_PROPS=<path>` supplies an offline CLI fixture. Rendering.Conformance, the verification host and the sample are not published.

Screenplay 7.1.0 / Contracts 6.13.0 admits ESM through V60; admission is not complete rendering support. Screens, agents, external systems/abilities, projection child ordering, set-once mappings, caller identity, text comparisons, audiences/availabilities, context `provide` values, ability invocations, graph collect and free screens report `STAGE-AXON-UNSUPPORTED-SEMANTICS` (warnings normally, refusals in strict mode). State-backed policies, policy reads/typed inputs/input mappings and query row narrowing report `STAGE-AXON-AUTHORIZATION` and deny endpoint and handler access, and so do commands and queries under an availability gate (module, feature, slice or own); narrowing denies even without explicit authorization. The ledger classifies all 1,168 reachable members, with no new Ignored rows. The six canonical Tracking document hashes are unchanged.

## Build with it from Studio

The packaged Axon builder runs this renderer for a Cratis Studio application, at the Screenplay, Code or Code and AI level, on your machine or in Docker: `cratis build run --level code --target axon`. The Cratis CLI bundles the renderer (`cratis render --target axon`), and Studio's `axon` build kit says how to verify the result with Maven. See [The Axon builder](https://docs.cratis.studio/developers/builders/local/axon/).

## Build and specs

Requires .NET 11. Run from this directory:

```sh
dotnet build Stage.Axon.slnx -c Release -warnaserror
dotnet build Stage.Axon.slnx -c Debug
dotnet test Stage.Axon.slnx -c Debug --framework net11.0 --no-build
```

Specs run from four projects: `Rendering.Axon` and `Rendering.Axon.Verification` (inline, compiled only in Debug), `Rendering.Conformance.Specs` and `Samples.MinimalTarget`. CI fails any of them that executes no specs. Repository analyzers run during both builds; Release treats warnings as errors.

## Native Java method-body slots

The renderer pins `Cratis.Screenplay` 7.1.0 with Contracts 6.13.0. It can place resolved inline `java` bodies in three existing target-native methods: command handlers (`command`, `appender`, declared return type), standalone reaction effects (`input` and event `occurred` when present), and query performers (`query` and `repository`, the typed Spring Data repository, returning `List<Model>`). Native handlers for commands producing or releasing supported property- or event-occurrence-uniqueness events receive a `ModeledConstraints.enforcing` appender in a private body method. It reserves/releases before each append in the same unit of work; any failure during enforcement or delegated append, even if swallowed, fails prepare-commit. Unsupported constraints and bodies naming another appender, sink, gateway or store, or containing a Java Unicode escape (`\u` sequence), still fail closed with `STAGE-AXON-0801`; the lexical guard is defense in depth, not containment.

Property uniqueness allows the same owner to reassert a value; changing it releases the previous claim in the same unit of work. Event-occurrence uniqueness is non-idempotent per constraint and event-source owner until a `ReleasedBy` event reopens it. The owner is the event's primary tag component (also for release), not an arbitrary event property or the complete tag set. Support requires `EventSequence`, nonempty resolved event targets, no target properties and resolvable primary tags with nonnumeric or integral identities. Non-integral numeric primary tags (including decimal concepts) fail closed with `STAGE-AXON-0801`, avoiding numeric normalization that could merge distinct source identities. Property-uniqueness normalization is unchanged. Commit publishes reservations, rollback discards them, and swallowed conflicts still fail prepare-commit. In-memory reservations reject contenders immediately without retry, including contenders whose holder later rolls back. The `constrained-java-bodies` corpus application exercises property and occurrence uniqueness through native and modeled handlers; native proofs run in CI. These are method slots, **not** a universal context-object ABI. Preparation, validation, supported security and reaction identity cleanup remain around the body; an admitted command body owns effects and returns instead of also executing modeled appends.

- Release note (#64): enforce event-occurrence uniqueness per event source in the append unit of work, with release and rollback support, and native-handler proofs for both in-memory and JPA profiles.

Each resolvable single inline `java` authorization policy is placed natively as its own Spring `@Component` bean in a separate `infrastructure/<Name>Policy.java` compilation unit, so lexical scope escape in one trusted body cannot reach a sibling policy. Endpoints check it with `@PreAuthorize("isAuthenticated() and @<name>Policy.check(authentication)")`. Any Java Unicode escape occurrence in a policy body is rejected (including in literals/comments); no brace-balancing heuristic is used. A body sees `Authentication authentication` and, when it reads claims, `claims` (the bearer JWT's token attributes; non-JWT callers are denied). It must return `boolean`. Bodies that read authentication details are refused. No demo identity or claims attachment is generated. Inline-policy compositions (AND, OR, NOT) deny at both endpoint and handler with STAGE-AXON-AUTHORIZATION. Anonymous/unauthenticated callers, unsupported constructs, missing bodies, exceptions and errors never become grants. Sites without inline policies retain their existing mapping. Purity is the author's obligation, not sandbox enforcement. Inline policy bodies are trusted, unsandboxed application code.

Admission requires context revision 1 and result revision 1 (result revision 2 for live query performers), matching owner and role, resolved unambiguous non-provisional identity, and content whose UTF-8 SHA-256 matches the requirement. Bodies must be **LF-only**: any CR, including CRLF, is rejected with attributed diagnostics/comments (strict mode refuses), not silently normalized or emitted as binary. Admitted bytes, indentation, literals and qualified names are copied unchanged; use qualified names for extra Java types. File-backed, foreign-language, missing, stale and unsupported-contract bodies remain unplaced. Scoped unplaced requirements are recorded in `runtime/UnsupportedImplementations.java` and `UNSUPPORTED.md`; foreign languages use `STAGE-AXON-IMPL-LANGUAGE` (the warning names the authored language and the remedy; strict mode refuses), other unsupported slots use `STAGE-AXON-0403` alongside their feature diagnostics. Pure inline Java reducer transitions use the same admission checks and are placed verbatim in `reduce(event, current, message)`. Authors own purity; Axon does not verify it. Fully supported reducer view specifications execute generated JUnit tests; unplaced transitions retain `STAGE-AXON-0306` and return `current` (events are ignored until a supported body is authored; null stays absent).

### Slice 2 notes

- Generated command records now use import-aware type references with qualified collision fallback. (#10)
- Command/reaction streams and entity selectors import the owning `EventTags` type, never the constant as a type. (#10)
- Entity injection uses nullable stream snapshots; absent state rejects required decision reads. (part of #3)
- Generated enum JSON retains declared values such as 10/30 through `@JsonValue`/`@JsonCreator`; broad ordinal-module registration is omitted. (part of #3)
- Compiler pinning, native method slots and scoped unplaced-body diagnostics preserve unsupported intent rather than inventing results. (part of #3)

C# emitted-text assertions are not native execution proof. The Java fixtures and all generated applications still require the CI native gate below.

## Optional persistent profile

By default event, token, uniqueness-claim and read-model data are held in memory (read models in H2 through JPA) and are lost on restart. Applications whose model has no modeled constraints also get an opt-in `persistent` Spring profile (`./mvnw spring-boot:run -Dspring-boot.run.profiles=persistent`). It uses plain Axon Framework 5.4.1 auto-configuration (`JpaEventStoreAutoConfiguration`, `JpaAutoConfiguration`): `AggregateBasedJpaEventStorageEngine` stores events, `JpaTokenStore` stores tokens, and read models share one H2 file database under `data/`. Axon's JPA event storage cannot hold multi-tag (DCB) events, so the profile is not generated for models with modeled constraints; the renderer reports `STAGE-AXON-PERSISTENT` (informational, never a refusal) and those applications keep in-memory event storage.

## Native proof

Use JDK 25 and the generated Maven wrapper. The render destination must not exist.

Rendered applications pin the Stage Axon runtime. When that version is not yet published (a local or unreleased renderer build), install it first with the version the rendered `pom.xml` files name in `<stage-axon-runtime.version>`, as CI does:

```sh
dotnet run --project Source/Rendering.Axon.Verification -c Debug --no-build -- render .ai-work/corpus
(cd Source/Runtime && sh ./mvnw -B -Drevision=<runtime version> install)
(cd .ai-work/corpus && sh ./mvnw -B -fae verify)
dotnet run --project Source/Rendering.Axon.Verification -c Debug --no-build -- verify .ai-work/corpus
```

The last command requires passing native tests in every application and validates the exact disabled-test budget recorded in [`disabled-tests.json`](Source/Rendering.Axon.Verification/disabled-tests.json). Missing, failing, empty, all-skipped, unknown-reason, exceeded, and stale budgets fail. Do not raise budgets to obtain a passing run. See [the harness guide](Source/Rendering.Axon.Verification/README.md) for the boot smoke check and [the target guide](Documentation/guides/third-party-render-target.md) for renderer contracts and Axon limitations.

The build workflow runs Release/Debug builds, all spec projects with nonempty-result guards, package allowlist checks, and the native proof across all 32 applications. It needs no containers or Stage checkout. The publish workflow releases both the Java runtime (`io.cratis:stage-axon-runtime`, deployed to Maven Central first) and the renderer NuGet package.

Licensed under the [MIT license](LICENSE).
