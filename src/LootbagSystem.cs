using System.Text.Json;
using HarmonyLib;
using ProtoBuf;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
using static RetroTale.LootbagItem;

namespace RetroTale;

public sealed class LootbagSystem : ModSystem
{
    private const string ChannelName = "retrotale-lootbag";
    private readonly Harmony patch = new("retrotale.lootbag");
    private readonly Dictionary<string, Session> sessions = new(StringComparer.Ordinal);
    private readonly HashSet<BlockEntityGenericTypedContainer> chests = [];
    private readonly HashSet<BlockEntityGenericTypedContainer> busy = [];
    private static LootbagSystem? serverSystem;
    private ICoreServerAPI server = null!;
    private ICoreClientAPI client = null!;
    private IServerNetworkChannel send = null!;
    private IClientNetworkChannel requests = null!;
    private BagDialog? dialog;
    private int selected = -1;

    private sealed record Request(string Ticket = "", int Revision = 0, int Cell = -1, int Source = -1, int Page = -1);
    private sealed record View(string Ticket, int Revision, int Page, int Pages, long Remaining, string Title,
        CellView[] Cells, string[] Hotbar);
    private sealed record CellView(byte[] Stack);

    /// <summary>The game refuses bare arrays as network messages, so the JSON travels as text inside a class.</summary>
    [ProtoContract]
    public sealed class Packet
    {
        [ProtoMember(1)] public string Json = "";
    }

    private sealed class Session(ItemSlot slot, ItemStack stack)
    {
        public readonly string Ticket = Guid.NewGuid().ToString("N");
        public readonly ItemSlot Slot = slot;
        public readonly ItemStack Stack = stack;
        public int Revision;
        public int Page;
    }

    private sealed class BagDialog(string title, ICoreClientAPI api, System.Action<int> scroll)
        : GuiDialogGeneric(title, api)
    {
        public override string? ToggleKeyCombinationCode => null;

        public override void OnMouseWheel(MouseWheelEventArgs args)
        {
            if (args.delta == 0) return;
            args.SetHandled(true);
            scroll(-Math.Sign(args.delta));
        }
    }

    public override void Start(ICoreAPI api) => api.RegisterItemClass("RetroTaleLootbag", typeof(LootbagItem));

    public override void StartClientSide(ICoreClientAPI api)
    {
        client = api;
        requests = api.Network.RegisterChannel(ChannelName).RegisterMessageType<Packet>();
        requests.SetMessageHandler<Packet>(packet =>
            api.Event.EnqueueMainThreadTask(() => Show(JsonSerializer.Deserialize<View>(packet.Json)), "retrotale-lootbag-view"));
        api.Event.LeaveWorld += Close;
        PatchCrafting();
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        server = api;
        serverSystem = this;
        send = api.Network.RegisterChannel(ChannelName).RegisterMessageType<Packet>();
        send.SetMessageHandler<Packet>((player, packet) =>
        {
            if (packet.Json is not { Length: <= 512 }) return;
            Request? request;
            try { request = JsonSerializer.Deserialize<Request>(packet.Json); }
            catch (JsonException) { return; }
            if (request != null)
                api.Event.EnqueueMainThreadTask(() => Handle(player, request), "retrotale-lootbag-action");
        });
        api.Event.PlayerLeave += player => sessions.Remove(player.PlayerUID);
        api.Event.RegisterGameTickListener(Tick, 1000);
        PatchCrafting();
        patch.Patch(AccessTools.DeclaredMethod(typeof(BlockEntityGenericTypedContainer), "Initialize"),
            postfix: new HarmonyMethod(typeof(LootbagSystem), nameof(TrackChest)));
        var beforeRemoval = new HarmonyMethod(typeof(LootbagSystem), nameof(UnloadBeforeRemoval));
        patch.Patch(AccessTools.DeclaredMethod(typeof(ItemSlot), nameof(ItemSlot.TakeOut), [typeof(int)]), prefix: beforeRemoval);
        patch.Patch(AccessTools.DeclaredMethod(typeof(ItemSlot), nameof(ItemSlot.TakeOutWhole)), prefix: beforeRemoval);
    }

    private void PatchCrafting()
    {
        var method = AccessTools.DeclaredMethod(typeof(GridRecipe), nameof(GridRecipe.Matches),
            [typeof(IPlayer), typeof(IWorldAccessor), typeof(ItemSlot[]), typeof(int)]);
        if (Harmony.GetPatchInfo(method)?.Owners.Contains(patch.Id) == true) return;
        patch.Patch(method, postfix: new HarmonyMethod(typeof(LootbagSystem), nameof(CheckRecipe)));
    }

    private static void CheckRecipe(GridRecipe __instance, IPlayer __0, IWorldAccessor __1,
        ItemSlot[] __2, ref bool __result)
    {
        if (!__result || __0?.Entity == null ||
            __instance.Output?.Code is not { Domain: "retrotale" } output ||
            output.Path is not ("lootbag" or "bloatbag")) return;
        if (output.Path == "bloatbag")
        {
            __result = !__2.Any(slot => slot?.Itemstack is { Collectible: LootbagItem } input && Contents(input) != null);
            return;
        }
        int dimension = __0.Entity.Pos.Dimension;
        __result = __1.Side == EnumAppSide.Server
            ? __1.Api.ModLoader.GetModSystem<RetroSystem>().IsVoidDimension(dimension)
            : __0.Entity.WatchedAttributes.GetInt(VioletSkyRenderer.DimensionKey, -1) == dimension &&
                __0.Entity.WatchedAttributes.GetBool(VioletSkyRenderer.VoidSkyKey);
    }

    private static void TrackChest(BlockEntityGenericTypedContainer __instance, ICoreAPI __0)
    {
        if (__0.Side != EnumAppSide.Server || serverSystem is not { } system ||
            __instance.Block.Code.Path.Split('-')[0] != "chest") return;
        __instance.Inventory.SlotModified += _ =>
        {
            if (!system.busy.Contains(__instance)) system.chests.Add(__instance);
        };
        system.chests.Add(__instance);
    }

    private static void UnloadBeforeRemoval(ItemSlot __instance)
    {
        if (serverSystem is not { } system || __instance.Itemstack is not { Collectible: LootbagItem } stack ||
            Contents(stack) == null || __instance.Inventory == null) return;
        var chest = system.chests.FirstOrDefault(candidate => candidate.Inventory == __instance.Inventory);
        if (chest != null) system.ProcessChest(chest, allowTear: false);
    }

    internal void Open()
    {
        selected = -1;
        Send(new Request());
    }

    private void Send(Request request) => requests?.SendPacket(new Packet { Json = JsonSerializer.Serialize(request) });

    private void Handle(IServerPlayer player, Request request)
    {
        if (player.ConnectionState != EnumClientState.Playing || player.Entity is not { Alive: true } entity) return;
        var slot = player.InventoryManager.ActiveHotbarSlot;
        if (slot?.Itemstack is not { Collectible: LootbagItem } bag) return;
        bool overworld = entity.Pos.Dimension == 0;
        long remaining = UpdateClock(bag, overworld);
        if (remaining == 0) { Tear(slot, entity.Pos.XYZ); return; }

        string uid = player.PlayerUID;
        if (request.Ticket == "")
        {
            sessions[uid] = new Session(slot, bag);
        }
        else if (!sessions.TryGetValue(uid, out var current) || request.Ticket != current.Ticket ||
            request.Revision != current.Revision || current.Slot != slot || current.Stack != bag) return;

        var session = sessions[uid];
        int pages = Capacity(bag) / LootbagCapacity;
        if (request.Page >= 0) session.Page = Math.Min(request.Page, pages - 1);
        else if (request.Cell is >= 0 and < LootbagCapacity)
        {
            int index = session.Page * LootbagCapacity + request.Cell;
            if (request.Source >= 0)
            {
                var hotbar = player.InventoryManager.GetOwnInventory("hotbar");
                if (hotbar != null && request.Source < hotbar.Count && hotbar[request.Source] is { } source)
                    Deposit(source, bag, index);
            }
            else Withdraw(player, bag, index);
            remaining = UpdateClock(bag, overworld);
            slot.MarkDirty();
        }
        session.Revision++;
        Reply(player, session, pages, remaining);
    }

    private void Deposit(ItemSlot source, ItemStack bag, int index)
    {
        if (source.Itemstack is not { StackSize: > 0 } input || input.Collectible is LootbagItem ||
            input.Collectible.GetCollectibleInterface<IHeldBag>() != null) return;
        var contents = new DummySlot(At(bag, index, server.World)?.Clone());
        if (source.TryPutInto(server.World, contents, input.StackSize) > 0)
            Set(bag, index, contents.Itemstack);
    }

    private void Withdraw(IServerPlayer player, ItemStack bag, int index)
    {
        if (At(bag, index, server.World)?.Clone() is not { } contents) return;
        player.InventoryManager.TryGiveItemstack(contents, true);
        Set(bag, index, contents);
    }

    private void Reply(IServerPlayer player, Session session, int pages, long remaining)
    {
        var cells = Enumerable.Range(session.Page * LootbagCapacity, LootbagCapacity).Select(index =>
            At(session.Stack, index, server.World) is { } stack
                ? new CellView(stack.ToBytes()) : new CellView([])).ToArray();
        var hotbar = player.InventoryManager.GetOwnInventory("hotbar");
        string[] sources = hotbar == null ? [] : hotbar.Select(slot => slot.Itemstack is { } stack &&
            stack.Collectible is not LootbagItem ? Label(stack) : "").ToArray();
        var response = new View(session.Ticket, session.Revision, session.Page, pages, remaining,
            session.Stack.GetName(), cells, sources);
        send.SendPacket(new Packet { Json = JsonSerializer.Serialize(response) }, player);
    }

    private static string Label(ItemStack stack) => $"{stack.GetName()} ×{stack.StackSize}";

    private static long UpdateClock(ItemStack bag, bool overworld)
    {
        if (Contents(bag) == null) return Lifetime;
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long last = bag.Attributes.GetLong(LastKey, now);
        long remaining = bag.Attributes.GetLong(TimeKey, Lifetime);
        if (bag.Attributes.GetBool(OutsideKey)) remaining = Math.Max(0, remaining - Math.Max(0, now - last));
        if (!bag.Attributes.HasAttribute(LastKey) || bag.Attributes.GetBool(OutsideKey) != overworld)
        {
            bag.Attributes.SetLong(LastKey, now);
            bag.Attributes.SetBool(OutsideKey, overworld);
            bag.Attributes.SetLong(TimeKey, remaining);
        }
        return remaining;
    }

    private void Tick(float dt)
    {
        foreach (var player in server.World.AllOnlinePlayers)
        {
            if (player.Entity is not { Alive: true } entity) continue;
            entity.WalkInventory(slot =>
            {
                if (slot.Itemstack is { Collectible: LootbagItem } bag && Contents(bag) != null)
                {
                    bool changed = !bag.Attributes.HasAttribute(LastKey) ||
                        bag.Attributes.GetBool(OutsideKey) != (entity.Pos.Dimension == 0);
                    if (UpdateClock(bag, entity.Pos.Dimension == 0) == 0) Tear(slot, entity.Pos.XYZ);
                    else if (changed) slot.MarkDirty();
                }
                return true;
            });
        }
        foreach (var entity in server.World.LoadedEntities.Values.OfType<EntityItem>().ToArray())
        {
            if (!entity.Alive || entity.Itemstack is not { Collectible: LootbagItem } bag ||
                Contents(bag) == null || UpdateClock(bag, entity.Pos.Dimension == 0) > 0) continue;
            if (Spill(bag, entity.Pos.XYZ)) entity.Die(EnumDespawnReason.Expire);
        }
        foreach (var chest in chests.ToArray())
        {
            if (server.World.BlockAccessor.GetBlockEntity(chest.Pos) != chest || !ProcessChest(chest))
                chests.Remove(chest);
        }
    }

    private bool ProcessChest(BlockEntityGenericTypedContainer chest, bool allowTear = true)
    {
        if (!busy.Add(chest)) return true;
        try
        {
            bool pending = false;
            foreach (var slot in chest.Inventory)
            {
                if (slot.Itemstack is not { Collectible: LootbagItem } bag || Contents(bag) == null) continue;
                for (int i = 0; i < Capacity(bag); i++)
                {
                    if (At(bag, i, server.World)?.Clone() is not { } stack) continue;
                    var stored = new DummySlot(stack);
                    foreach (var target in chest.Inventory)
                    {
                        if (target == slot || target.Itemstack?.Collectible is LootbagItem) continue;
                        stored.TryPutInto(server.World, target, stored.StackSize);
                        if (stored.Empty) break;
                    }
                    Set(bag, i, stored.Itemstack);
                }
                if (UpdateClock(bag, chest.Pos.dimension == 0) == 0 && allowTear)
                {
                    Tear(slot, new Vec3d(chest.Pos.X + .5, chest.Pos.InternalY + .5, chest.Pos.Z + .5));
                    pending |= !slot.Empty;
                }
                else
                {
                    pending |= Contents(bag) != null;
                    slot.MarkDirty();
                }
            }
            return pending;
        }
        finally { busy.Remove(chest); }
    }

    private void Tear(ItemSlot slot, Vec3d at)
    {
        var bag = slot.Itemstack;
        if (bag == null) return;
        if (Spill(bag, at)) slot.Itemstack = null;
        slot.MarkDirty();
    }

    private bool Spill(ItemStack bag, Vec3d at)
    {
        for (int index = 0; index < Capacity(bag); index++)
        {
            if (At(bag, index, server.World) is not { } stack) continue;
            if (server.World.SpawnItemEntity(stack.Clone(), at) != null) Set(bag, index, null);
        }
        return Contents(bag) == null;
    }

    private void Show(View? view)
    {
        Close();
        if (view == null || client.World.Player?.InventoryManager.ActiveHotbarSlot?.Itemstack?.Collectible is not LootbagItem)
            return;
        bool RequestPage(int offset)
        {
            int page = Math.Clamp(view.Page + offset, 0, view.Pages - 1);
            if (page != view.Page) Send(new Request(view.Ticket, view.Revision, Page: page));
            return true;
        }
        var bounds = ElementBounds.FixedSize(730, 260).WithAlignment(EnumDialogArea.CenterMiddle);
        var next = new BagDialog(view.Title, client, offset => RequestPage(offset));
        var comp = client.Gui.CreateCompo("retrotale-void-lootbag", bounds)
            .AddShadedDialogBG(ElementBounds.Fixed(0, 0, 730, 260), true)
            .AddDialogTitleBar(view.Title, () => client.Event.EnqueueMainThreadTask(Close, "retrotale-lootbag-close"));
        var font = CairoFont.WhiteSmallText();
        comp.AddStaticText(Lang.Get(selected < 0 ? "retrotale:lootbag-withdraw" : "retrotale:lootbag-deposit"),
            font, ElementBounds.Fixed(12, 38, 710, 26));
        var display = new InventoryGeneric(LootbagCapacity, "retrotale-lootbag-display", client)
        {
            PutLocked = true,
            TakeLocked = true
        };
        for (int i = 0; i < view.Cells.Length; i++)
        {
            var cell = view.Cells[i];
            if (cell.Stack.Length > 0)
            {
                var stack = new ItemStack(cell.Stack);
                stack.ResolveBlockOrItem(client.World);
                display[i].Itemstack = stack;
            }
            int cellIndex = i;
            comp.AddSmallButton((i + 1).ToString(), () =>
            {
                Send(new Request(view.Ticket, view.Revision, cellIndex, selected));
                selected = -1;
                return true;
            }, ElementBounds.Fixed(14 + i % Columns * 58, 146 + i / Columns * 20, 51, 19));
        }
        comp.AddItemSlotGrid(display, _ => { }, Columns, ElementBounds.Fixed(16, 64, 696, 81));
        for (int i = 0; i < view.Hotbar.Length; i++)
        {
            if (view.Hotbar[i].Length == 0) continue;
            int index = i;
            string label = view.Hotbar[i];
            comp.AddSmallButton(label.Length > 10 ? label[..9] + "…" : label, () =>
            {
                selected = selected == index ? -1 : index;
                client.Event.EnqueueMainThreadTask(() => Show(view), "retrotale-lootbag-select");
                return true;
            }, ElementBounds.Fixed(14 + i * 68, 193, 65, 26));
        }
        if (view.Pages > 1)
        {
            comp.AddSmallButton("‹", () => RequestPage(-1), ElementBounds.Fixed(14, 230, 45, 25));
            comp.AddStaticText($"{view.Page + 1} / {view.Pages}", font, ElementBounds.Fixed(66, 232, 65, 25));
            comp.AddSmallButton("›", () => RequestPage(1), ElementBounds.Fixed(127, 230, 45, 25));
        }
        if (view.Remaining < Lifetime)
            comp.AddStaticText(Lang.Get("retrotale:lootbag-remaining", TimeSpan.FromMilliseconds(view.Remaining).ToString(@"m\:ss")),
                font, ElementBounds.Fixed(216, 232, 475, 25));
        dialog = next;
        dialog.SingleComposer = comp.Compose();
        dialog.TryOpen();
    }

    private void Close()
    {
        if (dialog == null) return;
        dialog.TryClose();
        client.Gui.LoadedGuis.Remove(dialog);
        dialog.Dispose();
        dialog = null;
    }

    public override void Dispose()
    {
        Close();
        if (serverSystem == this) serverSystem = null;
        patch.UnpatchAll(patch.Id);
    }
}
