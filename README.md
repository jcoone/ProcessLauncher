# ProcessLauncher

A .NET 8 WinForms application for launching and managing sequences of processes.

## Features

- Launch individual processes or run all commands in sequence
- Configurable commands via `commands.json`
- Capture stdout/stderr output from console processes
- Drag-to-reorder commands
- Kill running processes
- Email sequence logs (plain text + JSON) via SMTP

## Configuration

Edit `commands.json` in the application directory to define your commands and email settings.
