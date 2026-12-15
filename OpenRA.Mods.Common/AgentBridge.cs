#region Copyright & License Information
/*
 * Copyright (c) The OpenRA Developers and Contributors
 * This file is part of OpenRA, which is free software. It is made
 * available to you under the terms of the GNU General Public License
 * as published by the Free Software Foundation, either version 3 of
 * the License, or (at your option) any later version. For more
 * information, see COPYING.
 */
#endregion

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using OpenRA.Graphics;
using OpenRA.Mods.Common.Commands;
using OpenRA.Mods.Common.Traits;
using OpenRA.Mods.Common.Widgets;
using OpenRA.Traits;
using OpenRA.Widgets;

namespace OpenRA.Mods.Common
{
	/// <summary>
	/// Dev tool: a local HTTP control API so an agent can drive and inspect a running game.
	/// Enabled only with Launch.AgentPort; listens on 127.0.0.1. Requests are executed on the game thread.
	/// Endpoints: GET /state[?all=1], GET /screenshot[?center=id|me][&amp;cell=x,y], POST /camera, POST /order,
	/// POST /click, POST /select, POST /chat.
	/// </summary>
	public static class AgentBridge
	{
		static HttpListener listener;

		public static void Start(int port)
		{
			if (listener != null)
				return;

			listener = new HttpListener();
			listener.Prefixes.Add($"http://127.0.0.1:{port}/");
			try
			{
				listener.Start();
			}
			catch (HttpListenerException e)
			{
				// e.g. the port is taken by another game: play on without the API
				Log.Write("debug", $"[agent] control API not started on port {port}: {e.Message}");
				listener = null;
				return;
			}

			new Thread(Listen) { IsBackground = true, Name = "AgentBridge" }.Start();
			Log.Write("debug", $"[agent] control API listening on 127.0.0.1:{port}");
		}

		static void Listen()
		{
			while (listener.IsListening)
			{
				HttpListenerContext context;
				try
				{
					context = listener.GetContext();
				}
				catch (Exception)
				{
					return;
				}

				try
				{
					Respond(context);
				}
				catch (Exception e)
				{
					Log.Write("debug", $"[agent] request failed: {e.Message}");
				}
			}
		}

		static void Respond(HttpListenerContext context)
		{
			var request = context.Request;
			string body;
			using (var reader = new StreamReader(request.InputStream, Encoding.UTF8))
				body = reader.ReadToEnd();

			var path = request.Url.AbsolutePath.TrimEnd('/');
			var query = request.QueryString;

			object result;
			int status;

			// Browsers send Origin on cross-site requests, and a plain GET (e.g. <img>) carries none:
			// only local tools (curl, ctl.sh) may drive the game, and only reads may be GETs
			if (request.Headers["Origin"] != null)
				(result, status) = (new { error = "browser requests are not allowed" }, 403);
			else if (request.HttpMethod != "POST" && path != "/state" && path != "/screenshot")
				(result, status) = (new { error = "use POST" }, 405);
			else
			{
				// Completed on the game thread; a late completion after the timeout is harmless
				var done = new TaskCompletionSource<(object Result, int Status)>(TaskCreationOptions.RunContinuationsAsynchronously);
				Game.RunAfterTick(() =>
				{
					try
					{
						// Like UI input, agent commands are unsynced: they may only act on the world through orders
						done.TrySetResult((Sync.RunUnsynced(Game.CurrentWorld, () => Dispatch(path, body, query)), 200));
					}
					catch (Exception e)
					{
						done.TrySetResult((new { error = e.Message }, 400));
					}
				});

				(result, status) = done.Task.Wait(10000) ? done.Task.Result : (new { error = "game thread did not respond" }, 504);
			}

			// Screenshots are encoded on a worker thread: wait for the file to be complete
			if (result is ScreenshotResult shot)
			{
				WaitForFile(shot.Path);
				result = new { path = shot.Path };
			}

			var json = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(result));
			context.Response.StatusCode = status;
			context.Response.ContentType = "application/json";
			context.Response.OutputStream.Write(json, 0, json.Length);
			context.Response.Close();
		}

		sealed record ScreenshotResult(string Path);

		static AutoTarget ActiveAutoTarget(Actor a) => a.TraitsImplementing<AutoTarget>().FirstOrDefault(t => !t.IsTraitDisabled);

		static void WaitForFile(string path)
		{
			var lastSize = -1L;
			for (var i = 0; i < 100; i++)
			{
				Thread.Sleep(50);
				if (!File.Exists(path))
					continue;

				var size = new FileInfo(path).Length;
				if (size > 0 && size == lastSize)
					return;

				lastSize = size;
			}
		}

		static object Dispatch(string path, string body, System.Collections.Specialized.NameValueCollection query)
		{
			// Clean exit (like the in-game quit) so the replay gets its metadata and stays playable
			if (path == "/quit")
			{
				Game.Exit();
				return new { quitting = true };
			}

			var world = Game.CurrentWorld ?? throw new InvalidOperationException("no world loaded");
			var args = string.IsNullOrWhiteSpace(body) ? default : JsonElement.Parse(body);

			return path switch
			{
				"/state" => State(world, query["all"] == "1"),
				"/screenshot" => Screenshot(world, query["center"], query["cell"]),
				"/camera" => Camera(world, args),
				"/order" => IssueOrder(world, args),
				"/click" => Click(world, args),
				"/select" => Select(world, args),
				"/chat" => Chat(world, args),
				_ => throw new InvalidOperationException($"unknown endpoint '{path}'")
			};
		}

		static object State(World world, bool all)
		{
			var local = world.LocalPlayer;
			var turns = world.WorldActor.TraitOrDefault<TurnManager>();

			object turn = null;
			if (turns != null && turns.Enabled)
				turn = new
				{
					phase = turns.Phase.ToString(),
					number = turns.TurnNumber,
					ticksLeft = turns.TicksLeftInPhase,
					waitingFor = turns.PlayersToWaitFor.Select(p => p.ResolvedPlayerName).ToArray(),
					plannedOrders = local != null ? turns.PlannedOrderCount(local) : 0
				};

			var actors = world.Actors
				.Where(a => a.IsInWorld && !a.IsDead && a.OccupiesSpace != null && (all || a.Owner == local))
				.Select(a => new
				{
					id = a.ActorID,
					type = a.Info.Name,
					owner = a.Owner.ResolvedPlayerName,
					cell = new[] { a.Location.X, a.Location.Y },
					idle = a.IsIdle,
					activity = a.CurrentActivity?.GetType().Name,
					stance = ActiveAutoTarget(a)?.PredictedStance.ToString(),
					home = ActiveAutoTarget(a)?.LeashHome is CPos home ? new[] { home.X, home.Y } : null
				})
				.ToArray();

			var production = local == null ? [] : world.ActorsWithTrait<ProductionQueue>()
				.Where(q => q.Actor.Owner == local && q.Trait.Enabled)
				.Select(q => new
				{
					queue = q.Trait.Info.Type,
					actor = q.Actor.ActorID,
					buildable = q.Trait.BuildableItems().Select(i => i.Name).ToArray(),
					queued = q.Trait.AllQueued().Select(i => new { item = i.Item, done = i.Done, remainingTicks = i.RemainingTime }).ToArray()
				})
				.ToArray();

			return new
			{
				tick = world.WorldTick,
				paused = world.Paused,
				localPlayer = local?.ResolvedPlayerName,
				playerActor = local?.PlayerActor.ActorID,
				screen = new[] { Game.Renderer.Resolution.Width, Game.Renderer.Resolution.Height },
				turn,
				players = world.Players.Where(p => p.Playable && !p.NonCombatant).Select(p => new
				{
					name = p.ResolvedPlayerName,
					bot = p.BotType,
					win = p.WinState.ToString(),
					submitted = turns != null && turns.HasSubmitted(p),
					cash = p.PlayerActor.TraitOrDefault<PlayerResources>()?.GetCashAndResources()
				}).ToArray(),
				selection = world.Selection.Actors.Select(a => a.ActorID).ToArray(),
				actors,
				production
			};
		}

		/// <summary>Centers the view first if asked (actor id, "me" = my base or first unit, or a cell), then captures after a fresh render.</summary>
		static object Screenshot(World world, string center, string cell)
		{
			var centered = false;
			if (cell != null)
			{
				var xy = cell.Split(',');
				var target = new CPos(int.Parse(xy[0], NumberFormatInfo.InvariantInfo), int.Parse(xy[1], NumberFormatInfo.InvariantInfo));
				centered = CenterOn(world.Map.CenterOfCell(target));
			}
			else if (center != null)
				centered = CenterOn(ResolveCenter(world, center));

			var dir = Path.Combine(Platform.SupportDir, "Screenshots", "agent");
			Directory.CreateDirectory(dir);
			var path = Path.Combine(dir, $"agent-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.png");

			// The screen buffer holds the last rendered frame: after moving the camera, wait for new frames
			if (centered)
				Game.RunAfterDelay(200, () => Game.Renderer.SaveScreenshot(path));
			else
				Game.Renderer.SaveScreenshot(path);

			return new ScreenshotResult(path);
		}

		/// <summary>{"center": id | "me"} or {"cell": [x, y]}.</summary>
		static object Camera(World world, JsonElement args)
		{
			var pos = args.TryGetProperty("cell", out var cell)
				? world.Map.CenterOfCell(ToCell(cell))
				: ResolveCenter(world, args.GetProperty("center").ToString());

			CenterOn(pos);
			return new { centeredOn = new[] { world.Map.CellContaining(pos).X, world.Map.CellContaining(pos).Y } };
		}

		static WPos ResolveCenter(World world, string center)
		{
			if (center == "me")
			{
				var mine = world.Actors.Where(a => a.Owner == world.LocalPlayer && a.IsInWorld && !a.IsDead && a.OccupiesSpace != null).ToList();
				var focus = mine.FirstOrDefault(a => a.Info.HasTraitInfo<BuildingInfo>()) ?? mine.FirstOrDefault()
					?? throw new InvalidOperationException("local player has no units");
				return focus.CenterPosition;
			}

			var id = uint.Parse(center, NumberFormatInfo.InvariantInfo);
			var actor = world.GetActorById(id) ?? throw new InvalidOperationException($"no actor {id}");
			return actor.CenterPosition;
		}

		static bool CenterOn(WPos pos)
		{
			Game.GetCurrentWorldRenderer().Viewport.Center(pos);
			return true;
		}

		/// <summary>
		/// {"actor": id | "player", "order": "Move", "cell": [x, y] | "targetActor": id,
		///  "targetString": "...", "extraData": n, "extraLocation": [x, y], "queued": bool}.
		/// </summary>
		static object IssueOrder(World world, JsonElement args)
		{
			var subject = ResolveActor(world, args.GetProperty("actor"));
			var orderString = args.GetProperty("order").GetString();

			var target = Target.Invalid;
			if (args.TryGetProperty("cell", out var cell))
				target = Target.FromCell(world, ToCell(cell));
			else if (args.TryGetProperty("targetActor", out var targetActor))
				target = Target.FromActor(ResolveActor(world, targetActor));

			var queued = args.TryGetProperty("queued", out var q) && q.GetBoolean();
			var order = new Order(orderString, subject, target, queued);

			if (args.TryGetProperty("targetString", out var ts))
				order.TargetString = ts.GetString();

			if (args.TryGetProperty("extraData", out var ed))
				order.ExtraData = ed.GetUInt32();

			if (args.TryGetProperty("extraLocation", out var el))
				order.ExtraLocation = ToCell(el);

			world.IssueOrder(order);
			return new { issued = orderString, subject = subject.ActorID, target = target.Type.ToString() };
		}

		/// <summary>
		/// {"widget": "END_TURN"} clicks a button by id; {"cell": [x, y]} or {"x": n, "y": n} sends real mouse input
		/// ("button": "left" | "right", default left) through the UI, exactly like a player click.
		/// </summary>
		static object Click(World world, JsonElement args)
		{
			if (args.TryGetProperty("widget", out var id))
			{
				var widget = Ui.Root.GetOrNull(id.GetString()) ?? throw new InvalidOperationException($"no widget '{id.GetString()}'");
				if (widget is not ButtonWidget button)
					throw new InvalidOperationException($"widget '{widget.Id}' is not a button");

				if (!button.IsVisible())
					return new { clicked = false, reason = "not visible" };

				if (button.IsDisabled())
					return new { clicked = false, reason = "disabled" };

				button.OnClick();
				return new { clicked = true, widget = widget.Id };
			}

			int2 location;
			if (args.TryGetProperty("cell", out var cell))
			{
				var wr = Game.GetCurrentWorldRenderer();
				var pos = world.Map.CenterOfCell(ToCell(cell));
				wr.Viewport.Center(pos);
				location = wr.Viewport.WorldToViewPx(wr.ScreenPxPosition(pos));
			}
			else
				location = new int2(args.GetProperty("x").GetInt32(), args.GetProperty("y").GetInt32());

			var mouseButton = args.TryGetProperty("button", out var b) && b.GetString() == "right" ? MouseButton.Right : MouseButton.Left;

			Viewport.LastMousePos = location;
			Ui.HandleInput(new MouseInput(MouseInputEvent.Move, MouseButton.None, location, int2.Zero, Modifiers.None, 0));
			var handledDown = Ui.HandleInput(new MouseInput(MouseInputEvent.Down, mouseButton, location, int2.Zero, Modifiers.None, 1));
			var handledUp = Ui.HandleInput(new MouseInput(MouseInputEvent.Up, mouseButton, location, int2.Zero, Modifiers.None, 1));

			return new { location = new[] { location.X, location.Y }, button = mouseButton.ToString(), handledDown, handledUp };
		}

		/// <summary>{"actors": [id, ...]} replaces the selection.</summary>
		static object Select(World world, JsonElement args)
		{
			var actors = args.GetProperty("actors").EnumerateArray().Select(a => ResolveActor(world, a)).ToList();
			world.Selection.Combine(world, actors, false, false);
			return new { selection = world.Selection.Actors.Select(a => a.ActorID).ToArray() };
		}

		/// <summary>{"text": "/endturn"} runs a chat command as the local player.</summary>
		static object Chat(World world, JsonElement args)
		{
			var text = args.GetProperty("text").GetString();
			var console = world.WorldActor.TraitOrDefault<ChatCommands>() ?? throw new InvalidOperationException("no chat commands");
			var isPlainChat = console.OnChat(Game.Settings.Player.Name, text);
			return new { ran = !isPlainChat, text };
		}

		static Actor ResolveActor(World world, JsonElement value)
		{
			if (value.ValueKind == JsonValueKind.String && value.GetString() == "player")
				return world.LocalPlayer?.PlayerActor ?? throw new InvalidOperationException("no local player");

			var id = value.GetUInt32();
			return world.GetActorById(id) ?? throw new InvalidOperationException($"no actor {id}");
		}

		static CPos ToCell(JsonElement cell) => new(cell[0].GetInt32(), cell[1].GetInt32());
	}
}
