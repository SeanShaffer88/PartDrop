# Contributing to PartDrop

Thank you for your help. Keep each change small and clear.

## Set up

You need the .NET 8 SDK. You need Windows to run the app. You can build and test the core library on any system.

## Build

Run this command in the repository root:

    dotnet build PartDrop.sln -c Release

## Test

Run the full gate before you open a pull request:

    dotnet format PartDrop.sln --verify-no-changes
    dotnet build PartDrop.sln -c Release
    dotnet test tests/PartDrop.Tests/PartDrop.Tests.csproj -c Release
    dotnet run --project tests/PartDrop.SmokeTests/PartDrop.SmokeTests.csproj -c Release

The gate must pass in full. Do not skip a step.

## Format and analysis

The build runs Roslyn analyzers. The build treats warnings as errors in the core and test projects. Run `dotnet format PartDrop.sln` to fix format issues. Do not add broad warning suppressions. Explain any single suppression in the pull request.

## Pull requests

- Open one pull request for one topic.
- Write a short summary. Name the user effect.
- Add or update tests for each behavior change.
- Update README.md, ROADMAP.md, and CHANGELOG.md when behavior changes.
- Keep the source file safe. PartDrop never changes the file the user drops.
- Do not add a new dependency without a clear reason in the pull request.

## Report a problem

Open an issue with the bug report form. Add steps to repeat the problem. Do not attach private presentations.
