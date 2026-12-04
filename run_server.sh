#!/usr/bin/env bash
# Starts the chat server on port 9999.
cd "$(dirname "$0")"
dotnet run --project ChatServer
