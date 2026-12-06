// SPDX-FileCopyrightText: yarb00 <https://www.yarb00.dev>
// SPDX-License-Identifier: MPL-2.0

// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System;
using System.Threading.Tasks;

namespace TsslInterpreter;

internal interface IScriptExecutor
{
	Task RunToEndAsync(Script script);
}

internal static class ScriptExecutor
{
	public static async Task RunToEndAsync(Script script)
	{
		throw new NotImplementedException();
	}
}
