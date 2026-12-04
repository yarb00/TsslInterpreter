// SPDX-FileCopyrightText: yarb00 <https://www.yarb00.dev>
// SPDX-License-Identifier: MPL-2.0

// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace TsslInterpreter;

internal enum ProgramError
{
	Unknown = 1,
	InvalidCliArguments,
	ScriptFileReadingFailed,
	EmptyScriptFile,
	InvalidScript,
}

internal static class Program
{
	public const string Name = "TsslInterpreter";

	public const string FriendlyName = "TSSL::Interpreter";

	public const string Website = "https://tssl.yarb00.dev";

	public const string UserAgentWebsite = Website;

	// The full name of the license, including its version (if applicable) and the word "License".
	public const string LicenseName = "Mozilla Public License 2.0";

	// The webpage that serves the full text of the license and will continue serving it in the future.
	public const string LicenseWebsite = $"{Website}/license/interpreter/v0.7.0+";

	public const string LanguageName = "Too Simple Scripting Language";

	public const string LanguageFileExtension = "toosimple";

	public static readonly string[] SupportedLanguageVersions = ["0.7"];

	public static readonly string[] DeprecatedLanguageVersions = ["0.2", "0.3", "0.4", "0.5", "0.6"];

	public static readonly Version Version = Assembly.GetExecutingAssembly().GetName().Version
		?? throw new UnreachableException("Assembly version cannot be null.");

	public static readonly string FriendlyVersion = Version.ToString(3);

	public static readonly string FullVersion = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
		?? throw new UnreachableException("Assembly informational version cannot be null.");

	private const string issueReportBaseUrl = $"{Website}/issue/report/client";

	private static readonly string title = $"{FriendlyName} v{FriendlyVersion}";

	private static readonly string separator = new('=', title.Length);

	private static readonly FrozenDictionary<ProgramError, string> messageByError = new Dictionary<ProgramError, string>
	{
		[ProgramError.Unknown] = "An error occurred.",
		[ProgramError.InvalidCliArguments] = "Received arguments are invalid.",
		[ProgramError.ScriptFileReadingFailed] = "An error occurred while reading the script file.",
		[ProgramError.EmptyScriptFile] = "The script file is empty.",
	}.ToFrozenDictionary();

	public static async Task Main(string[] args)
	{
		Console.InputEncoding = Console.OutputEncoding = Encoding.UTF8;
		Console.Title = title;

		if (!Debugger.IsAttached)
		{
			AppDomain.CurrentDomain.UnhandledException += static (_, e) => ReportUnhandledException((Exception)e.ExceptionObject);
			TaskScheduler.UnobservedTaskException += static (_, e) => ReportUnhandledException(e.Exception);
		}

		switch (args)
		{
			case ["--help" or "-h"]:
				PrintUsage();
				break;

			case [string filePath, "--parse-only" or "-p"] when !filePath.StartsWith('-'):
				Console.WriteLine((await ParseScriptFromFileAsync(filePath)).GetStructureTree());
				break;

			case ["--check-updates" or "-u"]:
				await CheckForUpdatesAsync();
				break;

			case ["--version" or "-v"]:
				Console.WriteLine(FullVersion);
				break;

			case ["--parse-only" or "-p"] or ["--parse-only" or "-p", _]:
				PrintUsageAndPanic("The correct argument format is `<path> -p` or `<path> --parse-only`.");
				break;

			case [['-', .. string rest]]:
				PrintUsageAndPanic($"Unknown option `-{rest}`.");
				break;

			case [string filePath]:
				await ExecuteScriptFromFileAsync(filePath);
				break;

			default:
				PrintUsageAndPanic();
				break;
		}
	}

	[DoesNotReturn]
	public static void Panic(ProgramError error = ProgramError.Unknown, string? message = null)
	{
		if (message is null && !messageByError.TryGetValue(error, out message)) message = messageByError[ProgramError.Unknown];

		Exit(message, exitCode: (int)error);

		throw new UnreachableException("Program.Exit does not return if exitCode is not null.");
	}

	public static void Exit(string? message = null, int? exitCode = 0)
	{
		if (message is not null || exitCode is not (0 or null))
		{
			Console.WriteLine();
			Console.WriteLine(separator);

			Console.Write(exitCode is 0 or null ? $"{FriendlyName} exited" : $"{FriendlyName} exited with code {exitCode}");

			if (message is null) Console.WriteLine('.');
			else
			{
				Console.WriteLine(':');
				Console.WriteLine(message);
			}
		}

		if (exitCode is not null) Environment.Exit(exitCode.Value);
	}

	[DoesNotReturn]
	private static void PrintUsageAndPanic(string? cause = null)
	{
		PrintUsage();
		Panic(ProgramError.InvalidCliArguments, cause);
	}

	private static void PrintUsage()
	{
		string prefix = Path.GetFileName(Environment.GetCommandLineArgs()[0]);

		if (!prefix.IsEmpty) prefix += ' ';

		Console.WriteLine($"""
			 _____
			|_   _|
			  | |  <  <  |
			  |_|   >  > |__
			[ {LanguageName.ToUpperOrdinal()} ]

			Welcome to {title}. Usage:
				Run a script file (*.{LanguageFileExtension}):
					{prefix}<path>
				Print this text (usage):
					{prefix}-h
					{prefix}--help
				Parse a script file (*.{LanguageFileExtension}) and print its syntax structure without actually running it:
					{prefix}<path> -p
					{prefix}<path> --parse-only
				Check for updates (THIS OPTION WILL CONTACT THE UPDATE SERVER BY DEFAULT!):
					{prefix}-u
					{prefix}--check-updates
				Print the version of {FriendlyName}:
					{prefix}-v
					{prefix}--version

			The following {LanguageName} versions are supported: `{string.Join("`, `", SupportedLanguageVersions)}`.

			Visit {Website} for more information.

			The source code of {FriendlyName} is licensed under the {LicenseName}.
			You should have received a file named "LICENSE.txt" with this executable. It contains the full text of the {LicenseName}.
			If you do not have this file, you can get the full text of the {LicenseName} online at:
			{LicenseWebsite}
			""");
	}

	private static async Task CheckForUpdatesAsync()
	{
		Console.WriteLine($"Welcome to {title}. Preparing to check for updates.");

		Console.WriteLine(Updater.UpdateDataLocation switch
		{
			UpdateDataLocation.Server => $"""
				Update data will be fetched from a remote server.
				To use a local file instead, set the "{Updater.UpdateDataLocationEnvironmentVariableName}" environment variable to an update data file path.
				""",
			UpdateDataLocation.Local => $"""
				Update data will be loaded from a local file.
				To fetch update data from the server instead, unset the "{Updater.UpdateDataLocationEnvironmentVariableName}" environment variable.
				""",
			_ => throw new UnreachableException("Update data location is invalid."),
		});

		Console.WriteLine("Getting the update data...");

		UpdateData updateData = await Updater.GetUpdateDataAsync();

		if (!updateData.IsUpdateAvailable) Console.WriteLine("You're using the latest version!");
		else Console.WriteLine($"""
			Version {updateData.LatestVersion} is available!

			Information about the update:
			{updateData.DetailsUrl}
			""");
	}

	private static async Task ExecuteScriptFromFileAsync(string filePath)
	{
		Script script = await ParseScriptFromFileAsync(filePath);

		try
		{
			await ScriptExecutor.RunToEndAsync(script);
		}
		catch (InvalidScriptException e)
		{
			ReportScriptError(e);
			throw;
		}
	}

	private static async Task<Script> ParseScriptFromFileAsync(string filePath)
	{
		string[] sourceLines;
		try
		{
			sourceLines = await File.ReadAllLinesAsync(filePath, Encoding.UTF8);
		}
		catch (Exception e)
		{
			Panic(ProgramError.ScriptFileReadingFailed, e.Message);
			throw;
		}

		if (sourceLines.Length == 0) Panic(ProgramError.EmptyScriptFile);

		Script script;
		try
		{
			script = Script.ParseFromLines(sourceLines);
		}
		catch (InvalidScriptException e)
		{
			ReportScriptError(e);
			throw;
		}

		return script;
	}

	[DoesNotReturn]
	private static void ReportScriptError(InvalidScriptException exception)
	{
		StringBuilder builder = new();

		builder.AppendLine();

		if (exception.Line == -1) builder.AppendLine("= Script error: =");
		else builder.AppendLine($"= Error on line {exception.Line}: =");

		builder.AppendLine(exception.Message);

		if (exception.Details is not null) builder.AppendLine($"""

			= Details: =
			{exception.Details}
			""");

		Panic(ProgramError.InvalidScript, builder.ToString());
	}

	private static void ReportUnhandledException(Exception e)
	{
		string
			issueTitle = $"Unhandled exception: `{e.GetType().Name}`",
			issueBody = $"""
				***Auto-generated by {FriendlyName}.***

				## Environment

				**{FriendlyName} version**: `{FullVersion}`

				**OS**: `{RuntimeInformation.OSDescription}`

				**RID**: `{RuntimeInformation.RuntimeIdentifier}`

				## Exception details

				```
				{e}
				```
				""",
			issueReportUrl = $"{issueReportBaseUrl}?title={Uri.EscapeDataString(issueTitle)}&body={Uri.EscapeDataString(issueBody)}";

		Exit($"""
			An unhandled exception occurred! x_x
			It's a serious error that should not normally happen.

			Below is a link that will take you to the official GitHub repository, with Issue's title and body partially prefilled with crash details.
			Please add more information about what you did that caused {FriendlyName} to crash.

			{issueReportUrl}

			If you know what you're doing, here are advanced details:
			{e}
			{separator}
			""", exitCode: null);
	}
}
