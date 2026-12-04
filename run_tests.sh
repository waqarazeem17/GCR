#!/usr/bin/env bash
# Builds everything, then runs the automatic socket tests.
set -e
cd "$(dirname "$0")"
dotnet build
dotnet run --project ChatTester --no-build
