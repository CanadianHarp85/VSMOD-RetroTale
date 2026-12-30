using System.Text;
using System.Text.Json;
using RetroTale.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;

namespace RetroTale;

public sealed class Platform : Block
{
    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer player, BlockSelection selection)
    {
        if (world.Side == EnumAppSide.Server && world.BlockAccessor.GetBlockEntity(selection.Position) is FocusEntity focus)
            focus.Interact(player);
        return true;
    }
}

public sealed class FocusEntity : BlockEntity
{
    private readonly TransplanarState state = new();
    private DestinationCatalog Catalog => Api.ModLoader.GetModSystem<RetroSystem>().Destinations;
    internal bool IsDynamic => Block?.Code.Path.StartsWith(DynamicPlatform.Family, StringComparison.Ordinal) == true;
    internal Guid? LinkId => state.Link?.Id;
    internal LinkState? ActiveLink => state.Link;
    internal string? LinkedDestinationName => state.Link is { } link && link.VisitDeadline > RetroSystem.Now
        ? Catalog.Get(link.DestinationId)?.Name
        : null;
    private List<ItemStack> items = new(TransplanarState.ChannelCount);
    internal long Deadline { get; private set; }
    internal Guid Session { get; private set; } = Guid.NewGuid();
    internal DestinationDefinition? Destination => IsDynamic
        ? Catalog.Match(state, items)
        : Catalog.Describe(items, Catalog.Township) != null ? Catalog.Township : null;
    internal bool Matched => Destination != null;

    // The Vulcan Forge needs two relics beside its sixteen items. They only wait here until the forge opens, and then go back to their owner.
    private List<ItemStack> relics = [];
    private bool forgeDialed;
    private bool ForgeFocused => IsDynamic && Catalog.MatchRecipe(items)?.Id == VulcanForge.DestinationId;
    /// <summary>Sitting on this Transplanar leads to the Vulcan Forge.</summary>
    internal bool ForgeReady => IsDynamic && Deadline == 0 && state.Ready && (forgeDialed || relics.Count == 2 && ForgeFocused);
    internal bool ForgeDialed => forgeDialed;
    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        if (api.Side == EnumAppSide.Client && IsDynamic)
            RegisterGameTickListener(_ => ShowFilledChannels(), 400);
        if (api.Side == EnumAppSide.Server) RegisterGameTickListener(_ =>
        {
            Expire(RetroSystem.Now);
            if (forgeDialed && Api.ModLoader.GetModSystem<RetroSystem>().Vulcan?.Unlocked != true)
            {
                forgeDialed = false;
                Refresh();
            }
            if (IsDynamic) DynamicPlatform.SetDialedAppearance(Api.World, Pos, Matched || ForgeReady || Deadline != 0);
            if (!Matched && !ForgeReady && Deadline == 0) return;
            double surface = IsDynamic ? DynamicPlatform.SurfaceHeight : 1;
            var a = new Vec3d(Pos.X + .12, Pos.InternalY + surface + .02, Pos.Z + .12);
            Api.World.SpawnParticles(4, ColorUtil.ToRgba(255, 0x66, 0x9c, 0x57), a, a.Clone().Add(.76, .1, .76),
                new Vec3f(-.1f, .1f, -.1f), new Vec3f(.1f, .45f, .1f), .7f, 0, .12f);
        }, 400);
    }

    internal void Interact(IPlayer player)
    {
        if (!Api.World.Claims.TryAccess(player, Pos, EnumBlockAccessFlags.Use)) return;
        Expire(RetroSystem.Now);
        if (Deadline != 0)
        {
            if (player is Vintagestory.API.Server.IServerPlayer server && player.InventoryManager.ActiveHotbarSlot.Empty &&
                LinkId is Guid id && Api.ModLoader.GetModSystem<RetroSystem>().TryCloseLink(server, id)) return;
            Tell(player, "The link is open. Wait for it to close before changing the Transplanar.");
            return;
        }
        if (IsDynamic && !DynamicPlatform.IsComplete(Api.World.BlockAccessor, Pos)) { Tell(player, "The Dynamic Transplanar is incomplete: all four 2x2 pieces are needed."); return; }
        var slot = player.InventoryManager.ActiveHotbarSlot;
        bool wasMatched = Matched || ForgeReady;
        bool creative = player.WorldData.CurrentGameMode == EnumGameMode.Creative;
        if (IsDynamic && !slot.Empty && VulcanForge.IsRelic(slot.Itemstack))
        {
            OfferRelic(player, slot);
            return;
        }
        if (IsDynamic && !slot.Empty)
        {
            var stack = slot.Itemstack;
            if (stack.Collectible.Code.ToString() == MateraContainerItem.CompletedCode)
            {
                // Creative testing shortcut: the container also completes the repairs.
                if (creative && !state.Repaired)
                    foreach (var r in TransplanarState.RepairTargets) state.ContributeRepair(r.Key, r.Value);
                if (state.MateraTotal >= TransplanarState.MateraTarget * TransplanarState.MateraCategories.Count)
                    { UpdateDial(); Tell(player, "All Matera reserves are already full."); return; }
                if (state.ReplenishMatera()) { UpdateDial(); Tell(player, "Matera reserves replenished.", false); }
                return;
            }
            if (stack.Collectible.Code.ToString() == "game:paper-parchment" &&
                Destination is { Implemented: true })
            {
                if (TryInscribe(slot) is { } directive)
                {
                    if (slot.Empty) { slot.Itemstack = directive; slot.MarkDirty(); }
                    else if (!player.InventoryManager.TryGiveItemstack(directive, true) && directive.StackSize > 0)
                        Api.World.SpawnItemEntity(directive, Pos.ToVec3d().Add(.5, DynamicPlatform.SurfaceHeight, .5));
                }
                return;
            }
            if (stack.Item is Directive)
            {
                if (!TryRedeem(slot)) Tell(player, Vintagestory.API.Config.Lang.Get("retrotale:notice-directive-invalid"));
                else if (!wasMatched && Matched) PlayDialedSound();
                return;
            }
            if (stack.Collectible.Code.ToString() == MateraInputs.Sanzu)
            {
                if (state.HasSanzu) { Tell(player, "A Sanzu Rift is already installed."); return; }
                if (state.TryInstallSanzu())
                {
                    if (!creative) Take(slot, 1);
                    UpdateDial();
                    Tell(player, "Sanzu Rift installed.", false);
                }
                return;
            }
            bool canFocus = Catalog.CanFocus(stack);
            if (!canFocus || player.Entity.Controls.Sneak)
            {
                if (MateraInputs.Repair(stack) is { } repair)
                {
                    int used = state.ContributeRepair(repair, stack.StackSize);
                    if (used == 0) Tell(player, "That repair is already complete.");
                    Take(slot, used);
                }
                else if (MateraInputs.Solid(stack) is { } category)
                    Take(slot, state.ContributeMatera(category, stack.StackSize));
                else if (MateraInputs.TryWater(stack, TransplanarState.MateraTarget - state.Matera.GetValueOrDefault("water"),
                    out var drained, out int litres) && state.ContributeMatera("water", litres) == litres)
                {
                    slot.Itemstack = drained;
                    slot.MarkDirty();
                }
                UpdateDial();
                return;
            }
        }
        if (!slot.Empty && items.Count < TransplanarState.ChannelCount)
        {
            items.Add(slot.TakeOut(1));
            slot.MarkDirty();
            forgeDialed = false;
        }
        else if (slot.Empty && player.Entity.Controls.Sneak && forgeDialed) forgeDialed = false;
        else if (slot.Empty && player.Entity.Controls.Sneak && relics.Count > 0)
        {
            var relic = relics[^1];
            player.InventoryManager.TryGiveItemstack(relic, true);
            if (relic.StackSize > 0) return;
            relics.RemoveAt(relics.Count - 1);
        }
        else if (slot.Empty && player.Entity.Controls.Sneak && items.Count > 0)
        {
            var stack = items[^1];
            player.InventoryManager.TryGiveItemstack(stack, true);
            if (stack.StackSize > 0) return;
            items.RemoveAt(items.Count - 1);
        }
        else return;
        UpdateDial();

        void UpdateDial()
        {
            Refresh();
            if (!wasMatched && (Matched || ForgeReady)) PlayDialedSound();
        }
    }

    private void OfferRelic(IPlayer player, ItemSlot slot)
    {
        string Text(string key) => Vintagestory.API.Config.Lang.Get("retrotale:" + key);
        if (Api.ModLoader.GetModSystem<RetroSystem>().Vulcan?.Unlocked == true)
        {
            // Once the forge is permanent, the two relics select it without any other focus.
            if (VulcanForge.HoldsBothRelics(player)) DialForge(player);
            else Tell(player, Text("vulcan-dt-both"));
            return;
        }
        if (!ForgeFocused) { Tell(player, Text("vulcan-dt-items")); return; }
        if (relics.Any(relic => relic.Collectible.Code == slot.Itemstack!.Collectible.Code)) { Tell(player, Text("vulcan-dt-placed")); return; }
        relics.Add(slot.TakeOut(1));
        slot.MarkDirty();
        Refresh();
        if (ForgeReady) PlayDialedSound();
        else if (relics.Count == 2) Tell(player, Text("vulcan-dt-supplies"));
    }

    /// <summary>Selects the permanent Vulcan Forge. Focus items that already lie here stay where they are.</summary>
    internal bool DialForge(IPlayer player)
    {
        string? problem = Deadline != 0 ? "vulcan-dt-linked" : !state.Ready ? "vulcan-dt-supplies" : null;
        if (problem != null)
        {
            Tell(player, Vintagestory.API.Config.Lang.Get("retrotale:" + problem));
            return false;
        }
        if (!forgeDialed)
        {
            forgeDialed = true;
            Refresh();
            PlayDialedSound();
        }
        Tell(player, Vintagestory.API.Config.Lang.Get("retrotale:vulcan-dt-dialed"), false);
        return true;
    }

    /// <summary>Uses up the sixteen items and hands over the relics. Restore undoes it.</summary>
    internal (List<ItemStack> Items, List<ItemStack> Relics) SpendForgeFocus()
    {
        var spent = (items, relics);
        items = new(TransplanarState.ChannelCount);
        relics = [];
        forgeDialed = true;
        Refresh();
        return spent;
    }

    internal void RestoreForgeFocus((List<ItemStack> Items, List<ItemStack> Relics) spent)
    {
        (items, relics) = spent;
        forgeDialed = false;
        Refresh();
    }

    private void PlayDialedSound() =>
        Api.World.PlaySoundAt(new AssetLocation("game", "sounds/effect/translocate-active"),
            Pos.X + .5, Pos.InternalY + (IsDynamic ? DynamicPlatform.SurfaceHeight : 1), Pos.Z + .5, null, false, 18);

    internal ItemStack? TryInscribe(ItemSlot paper)
    {
        if (Api.Side != EnumAppSide.Server || !IsDynamic || Deadline != 0 || Destination is not { Implemented: true } destination ||
            paper.Empty || paper.Itemstack.Collectible.Code.ToString() != "game:paper-parchment" ||
            Directive.Inscribe(Api.World, items, destination.Id) is not { } output) return null;

        paper.TakeOut(1);
        items.Clear();
        paper.MarkDirty();
        Refresh();
        return output;
    }

    internal bool TryRedeem(ItemSlot scroll)
    {
        if (Api.Side != EnumAppSide.Server || !IsDynamic || Deadline != 0 ||
            items.Count != 0 || scroll.Empty || Directive.Read(Api.World, scroll.Itemstack, Catalog, out var id) is not { } restored ||
            Catalog.MatchRecipe(restored) is not { Implemented: true } target || target.Id != id) return false;

        scroll.TakeOut(1);
        items = restored;
        scroll.MarkDirty();
        Refresh();
        return true;
    }

    private void Tell(IPlayer player, string message, bool error = true)
    {
        if (player is not Vintagestory.API.Server.IServerPlayer sp) return;
        if (error) sp.SendIngameError("retrotale-dt", message);
        else sp.SendMessage(Vintagestory.API.Config.GlobalConstants.GeneralChatGroup, message, EnumChatType.Notification);
    }

    private static void Take(ItemSlot slot, int count)
    {
        if (count <= 0) return;
        slot.TakeOut(count);
        slot.MarkDirty();
    }

    private void Refresh()
    {
        Session = Guid.NewGuid();
        MarkDirty();
    }

    private void ShowFilledChannels()
    {
        double[] along = [.40, .80, 1.20, 1.60];
        for (int i = 0; i < items.Count; i++)
        {
            double u = along[i % 4];
            var (x, z) = (i / 4) switch { 0 => (u, .12), 1 => (1.88, u), 2 => (2 - u, 1.88), _ => (.12, 2 - u) };
            var p = new Vec3d(Pos.X + x - .02, Pos.InternalY + DynamicPlatform.SurfaceHeight + .03, Pos.Z + z - .02);
            Api.World.SpawnParticles(2, ColorUtil.ToRgba(255, 225, 168, 78), p, p.Clone().Add(.04, .02, .04),
                new Vec3f(), new Vec3f(0, .05f, 0), .58f, 0, .09f);
        }
    }

    internal List<ItemStack>? Open(LinkState link)
    {
        if (IsDynamic)
        {
            if (Destination is not { Implemented: true } destination) return null;
            if (Catalog.Describe(items, destination) is not { } classified) return null;
            state.Focus = classified;
            if (!state.CommitLink(destination, link.Id, link.DimensionCode, link.OpenedAtUnixMs, link.Seed)) return null;
        }
        else state.Link = link;
        var consumed = items;
        items = new(TransplanarState.ChannelCount);
        Deadline = link.ExpiresAtUnixMs ?? long.MaxValue;
        return consumed;
    }

    internal void Cancel(List<ItemStack> consumed)
    {
        items = consumed;
        state.Link = null;
        Deadline = 0;
        MarkDirty();
    }
    internal void Expire(long now)
    {
        if (Deadline == long.MaxValue && state.Link is { ExpiresAtUnixMs: null } untimed &&
            !Api.ModLoader.GetModSystem<RetroSystem>().IsRegistered(untimed.Id))
            CloseUntimed(untimed.Id);
        if (Deadline == 0 || Deadline > now) return;
        if (state.Link is { } link)
        {
            var system = Api.ModLoader.GetModSystem<RetroSystem>();
            if (system.ShouldChargeWear(link.Id, now))
            {
                var loss = state.ApplyForcedExtractionWear(link.Id, Api.World.Rand);
                if (loss.Count > 0)
                    Api.Logger.Notification("[retrotale] DT {0} forced extraction wear: {1}; Sanzu retained={2}.",
                        Pos, string.Join(", ", loss.Select(p => $"{p.Key} -{p.Value}")), state.HasSanzu);
                system.AcknowledgeWear(link.Id);
            }
            state.CloseLink(link.Id);
        }
        Deadline = 0;
        Session = Guid.NewGuid();
        MarkDirty();
    }

    internal void CloseUntimed(Guid id)
    {
        if (state.Link is not { ExpiresAtUnixMs: null } link || link.Id != id) return;
        state.CloseLink(id);
        Deadline = 0;
        Refresh();
    }

    internal void UpdateLink(LinkState link)
    {
        if (LinkId != link.Id) return;
        state.Link = link;
        Deadline = link.VisitDeadline;
        MarkDirty();
    }

    public override void GetBlockInfo(IPlayer forPlayer, StringBuilder text)
    {
        base.GetBlockInfo(forPlayer, text);
        if (IsDynamic && Pos.dimension != 0)
        {
            text.AppendLine("Sit down (G) on the platform for 3 seconds to return.");
            return;
        }
        if (!IsDynamic) text.AppendLine($"Focus: {items.Count}/16");
        if (IsDynamic)
        {
            static string Check(bool complete) => complete ? "✓" : "☐";
            var recipe = Catalog.MatchRecipe(items);
            bool linked = Deadline > RetroSystem.Now;
            text.AppendLine($"{Check(state.Repaired && state.FullMatera)} Supplies (repairs and Matera)");
            text.AppendLine($"{Check(linked || forgeDialed || recipe != null)} Focus ({(forgeDialed ? Catalog.Get(VulcanForge.DestinationId)?.Name : linked ? "in use" : recipe?.Name ?? $"{items.Count}/16")})");
            text.AppendLine($"{Check(state.HasSanzu)} Bottled Sanzu Rift");
            text.AppendLine("Channels N/E/S/W (1–16):");
            for (int i = 0; i < 4; i++)
                text.AppendLine(string.Join(" | ", Enumerable.Range(i * 4, 4)
                    .Select(n => n < items.Count ? $"{n + 1}: {items[n].GetName()}" : $"{n + 1}: -")));
            if (recipe?.Id == VulcanForge.DestinationId && !forgeDialed)
                foreach (var relic in VulcanForge.Relics)
                    text.AppendLine($"{Check(relics.Any(stack => stack.Collectible.Code == relic))} {Vintagestory.API.Config.Lang.Get($"{relic.Domain}:item-{relic.Path}")}");
            text.AppendLine("Repairs: " + string.Join(", ", TransplanarState.RepairTargets.Select(p =>
                $"{p.Key} {state.Repairs.GetValueOrDefault(p.Key)}/{p.Value}")));
            text.AppendLine($"Matera: {state.MateraTotal}/1250 minimum ({state.NonemptyMateraCategories}/5 categories)");
            text.AppendLine(string.Join(", ", TransplanarState.MateraCategories.Select(k =>
                $"{k} {state.Matera.GetValueOrDefault(k)}/250")));
            if (!state.HasSanzu && Api.World.GetItem(new AssetLocation(MateraInputs.Sanzu)) == null)
                text.AppendLine("Bottled Sanzu Rift unavailable. Load Stand Resolute to obtain it.");
            text.AppendLine("Right-click for focus. Sneak + right-click for repairs or Matera.");
        }
        if (IsDynamic && state.Link is { } current && current.VisitDeadline > RetroSystem.Now)
        {
            if (current.TemporalGears > 0)
                text.AppendLine(Vintagestory.API.Config.Lang.Get("retrotale:dt-link-gears", current.TemporalGears));
            if (!current.IsOpen(RetroSystem.Now))
            {
                text.AppendLine(Vintagestory.API.Config.Lang.Get("retrotale:dt-link-return-only"));
                return;
            }
        }
        if (ForgeReady)
        {
            text.AppendLine("Sit down (G) on the platform for 3 seconds to travel.");
            return;
        }
        if (Destination is { Implemented: false }) return;
        if (Matched || Deadline > RetroSystem.Now)
        {
            if (!IsDynamic || LinkedDestinationName == null)
                text.AppendLine(LinkedDestinationName ?? Destination?.Name ?? Catalog.Township.Name);
            text.AppendLine("Sit down (G) on the platform for 3 seconds to travel.");
        }
        if (IsDynamic && Matched && Deadline == 0) text.AppendLine("Right-click with parchment to inscribe a directive.");
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetLong("deadline", Deadline);
        tree.SetBool("sanzu", state.HasSanzu);
        foreach (var p in state.Repairs) tree.SetInt("repair-" + p.Key, p.Value);
        foreach (var p in state.Matera) tree.SetInt("matera-" + p.Key, p.Value);
        if (state.Link is { } link)
        {
            tree.SetString("linkId", link.Id.ToString());
            tree.SetString("link", JsonSerializer.Serialize(link));
        }
        if (state.LastWearLink is { } last) tree.SetString("lastWear", last.ToString());
        var focus = new TreeAttribute();
        for (var i = 0; i < items.Count; i++) focus.SetItemstack(i.ToString(), items[i]);
        tree["focus"] = focus;
        tree.SetBool("forgeDialed", forgeDialed);
        for (int i = 0; i < 2; i++)
            if (i < relics.Count) tree.SetItemstack("relic" + i, relics[i]);
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor world)
    {
        base.FromTreeAttributes(tree, world);
        Deadline = tree.GetLong("deadline");
        state.HasSanzu = tree.GetBool("sanzu");
        foreach (var p in TransplanarState.RepairTargets)
            state.Repairs[p.Key] = Math.Clamp(tree.GetInt("repair-" + p.Key), 0, p.Value);
        foreach (var k in TransplanarState.MateraCategories)
            state.Matera[k] = Math.Clamp(tree.GetInt("matera-" + k), 0, TransplanarState.MateraTarget);
        state.LastWearLink = Guid.TryParse(tree.GetString("lastWear"), out var last) ? last : null;
        state.Link = Deadline != 0 && Guid.TryParse(tree.GetString("linkId"), out var id)
            ? new LinkState(id, Directive.TownshipId, "retrotale:township", "#669c57",
                Deadline - VisitCountdown.DurationMilliseconds, Deadline) : null;
        if (tree.GetString("link") is { Length: > 0 } encoded)
            state.Link = JsonSerializer.Deserialize<LinkState>(encoded);
        forgeDialed = tree.GetBool("forgeDialed");
        relics.Clear();
        for (int i = 0; i < 2; i++)
            if (tree.GetItemstack("relic" + i) is { } relic && relic.ResolveBlockOrItem(world)) relics.Add(relic);
        items.Clear();
        if (tree.GetTreeAttribute("focus") is not { } focus) return;
        for (var i = 0; i < TransplanarState.ChannelCount; i++)
            if (focus.GetItemstack(i.ToString()) is { } stack && stack.ResolveBlockOrItem(world)) items.Add(stack);
    }

    public override void OnBlockBroken(IPlayer byPlayer = null!)
    {
        if (Api.Side == EnumAppSide.Server)
            foreach (var item in items.Concat(relics)) Api.World.SpawnItemEntity(item, Pos.ToVec3d().Add(.5, .5, .5));
        items.Clear();
        relics.Clear();
        base.OnBlockBroken(byPlayer);
    }
}
