using System.Runtime.CompilerServices;
using ProtoBuf;
using RetroTale.Core;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace RetroTale;

[ProtoContract]
public sealed class MateraRequest
{
    [ProtoMember(1)] public int Action { get; set; }
    [ProtoMember(2)] public string Ticket { get; set; } = "";
    [ProtoMember(3)] public int Revision { get; set; }
    [ProtoMember(4)] public int Selection { get; set; }
}

[ProtoContract]
public sealed class MateraSnapshot
{
    [ProtoMember(1)] public string Ticket { get; set; } = "";
    [ProtoMember(2)] public int Revision { get; set; }
    [ProtoMember(3)] public int Category { get; set; } = -1;
    [ProtoMember(4)] public int Page { get; set; }
    [ProtoMember(5)] public int Pages { get; set; }
    [ProtoMember(6)] public int[] Reserves { get; set; } = [];
    [ProtoMember(7)] public List<string> Rows { get; set; } = [];
}

public sealed class MateraContainerSystem : ModSystem
{
    private const string Channel = "retrotale-matera";
    private const string ConfigFile = "retrotale-matera.json";
    private const int PageSize = 7;
    private const int Water = 2;
    private const int OpenAction = 0, CategoryAction = 1, ContributeAction = 2, PageAction = 3;
    private ICoreServerAPI server = null!;
    private IServerNetworkChannel send = null!;
    private ICoreClientAPI client = null!;
    private IClientNetworkChannel requests = null!;
    private ContainerDialog? dialog;
    private sealed class ContainerDialog(ICoreClientAPI api) : GuiDialogGeneric("Jonas' Matera Container", api)
    {
        public override string? ToggleKeyCombinationCode => null;
    }
    private int waterRate = 10;

    public sealed class Config { public int WaterUnitsPerSecond { get; set; } = 10; }
    private sealed class Session(ItemSlot slot, ItemStack stack)
    {
        public readonly string Ticket = Guid.NewGuid().ToString("N");
        public readonly ItemSlot Slot = slot;
        public readonly ItemStack Stack = stack;
        public int Revision;
        public int Category = -1;
        public int Page;
        public List<(ItemSlot Slot, ItemStack Stack)> Rows = [];
    }
    private sealed class WaterTick
    {
        public long ScheduledAt = -1;
        public long LastSample = -1;
        public double Fraction;
        public long NextSound;
    }

    private readonly Dictionary<string, Session> sessions = new();
    private readonly ConditionalWeakTable<EntityItem, WaterTick> waterTicks = new();

    public override void Start(ICoreAPI api) =>
        api.RegisterItemClass("RetroTaleMateraContainer", typeof(MateraContainerItem));

    public override void StartServerSide(ICoreServerAPI api)
    {
        server = api;
        try
        {
            var config = api.LoadModConfig<Config>(ConfigFile);
            if (config == null) { config = new Config(); api.StoreModConfig(config, ConfigFile); }
            waterRate = Math.Clamp(config.WaterUnitsPerSecond, 1, 500);
        }
        catch (Exception ex) { Mod.Logger.Warning("Ignoring invalid Matera configuration: {0}", ex.Message); }
        send = api.Network.RegisterChannel(Channel).RegisterMessageType<MateraRequest>().RegisterMessageType<MateraSnapshot>();
        send.SetMessageHandler<MateraRequest>((player, packet) =>
            api.Event.EnqueueMainThreadTask(() => Handle(player, packet), "retrotale-matera"));
        api.Event.PlayerLeave += player => sessions.Remove(player.PlayerUID);
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        client = api;
        requests = api.Network.RegisterChannel(Channel).RegisterMessageType<MateraRequest>().RegisterMessageType<MateraSnapshot>();
        requests.SetMessageHandler<MateraSnapshot>(snapshot =>
            api.Event.EnqueueMainThreadTask(() => Show(snapshot), "retrotale-matera-ui"));
        api.Event.LeaveWorld += Close;
    }

    internal void Open() => requests?.SendPacket(new MateraRequest());
    public override void Dispose() => Close();
    private void Close()
    {
        if (dialog == null) return;
        dialog.TryClose();
        client.Gui.LoadedGuis.Remove(dialog);
        dialog.Dispose();
        dialog = null;
    }

    private void Handle(IServerPlayer player, MateraRequest packet)
    {
        if (player.ConnectionState != EnumClientState.Playing || player.Entity is not { Alive: true }) return;
        var slot = player.InventoryManager.ActiveHotbarSlot;
        var stack = slot?.Itemstack;
        string uid = player.PlayerUID;
        if (!MateraContainerItem.IsDormant(stack))
        {
            sessions.Remove(uid);
            send.SendPacket(new MateraSnapshot(), player);
            return;
        }

        if (packet.Action == OpenAction)
        {
            sessions[uid] = new Session(slot!, stack!);
            SendView(player, sessions[uid], MateraContainerItem.Read(stack!));
            return;
        }

        if (!sessions.TryGetValue(uid, out var session) ||
            !ReferenceEquals(session.Slot, slot) || !ReferenceEquals(session.Stack, stack) ||
            session.Ticket != packet.Ticket || session.Revision != packet.Revision) return;
        var infusion = MateraContainerItem.Read(session.Stack);
        switch (packet.Action)
        {
            case CategoryAction:
                session.Category = infusion.CanFill(packet.Selection) ? packet.Selection : -1;
                session.Page = 0;
                break;
            case PageAction when session.Category >= 0:
                session.Page = Math.Max(0, packet.Selection);
                break;
            case ContributeAction when session.Category >= 0 && packet.Selection >= 0 &&
                packet.Selection < session.Rows.Count:
                var (source, saved) = session.Rows[packet.Selection];
                if (!ReferenceEquals(source.Itemstack, saved)) break;
                if (Contribute(session, source, infusion))
                {
                    if (infusion.Finished)
                    {
                        sessions.Remove(uid);
                        send.SendPacket(new MateraSnapshot(), player);
                        player.SendMessage(0, "Jonas' Matera Container is fully infused.", EnumChatType.Notification);
                        return;
                    }
                    if (!infusion.CanFill(session.Category)) { session.Category = -1; session.Page = 0; }
                }
                break;
        }
        SendView(player, session, infusion);
    }

    private bool Contribute(Session session, ItemSlot source, MateraInfusion infusion)
    {
        if (source.Empty || !source.CanTake() || source == session.Slot ||
            !ReferenceEquals(session.Slot.Itemstack, session.Stack) || !MateraContainerItem.IsDormant(session.Stack) ||
            infusion.Available(session.Category) <= 0) return false;
        var completed = MateraContainerItem.Replacement(server.World);
        if (completed == null) return false;
        var stack = source.Itemstack;
        int count;
        ItemStack? drained = null;
        if (session.Category == Water)
        {
            if (!MateraInputs.TryWater(stack, infusion.Available(Water), out drained, out count)) return false;
        }
        else
        {
            if (MateraInputs.Solid(stack) != TransplanarState.MateraCategories[session.Category]) return false;
            int intended = Math.Min(stack.StackSize, infusion.Available(session.Category));
            count = source.TakeOut(intended)?.StackSize ?? 0;
        }
        if (infusion.Contribute(session.Category, count) <= 0) return false;
        if (drained != null) source.Itemstack = drained;
        if (infusion.Finished) session.Slot.Itemstack = completed;
        else MateraContainerItem.Store(session.Stack, infusion);
        source.MarkDirty();
        session.Slot.MarkDirty();
        return true;
    }

    private void SendView(IServerPlayer player, Session session, MateraInfusion infusion)
    {
        var view = new MateraSnapshot
        {
            Ticket = session.Ticket, Revision = ++session.Revision, Category = session.Category,
            Reserves = infusion.Reserves.ToArray()
        };
        session.Rows = [];
        if (session.Category >= 0 && infusion.CanFill(session.Category))
        {
            var all = new List<(ItemSlot Slot, ItemStack Stack)>();
            foreach (string inventory in new[] { "hotbar", "backpack" })
            {
                if (player.InventoryManager.GetOwnInventory(inventory) is not { } inv) continue;
                foreach (var slot in inv)
                    if (!slot.Empty && slot != session.Slot && (session.Category == Water
                        ? MateraInputs.TryWater(slot.Itemstack, infusion.Available(Water), out _, out _)
                        : MateraInputs.Solid(slot.Itemstack) == TransplanarState.MateraCategories[session.Category]))
                        all.Add((slot, slot.Itemstack));
            }
            view.Pages = Math.Max(1, (all.Count + PageSize - 1) / PageSize);
            view.Page = session.Page = Math.Min(session.Page, view.Pages - 1);
            session.Rows = all.Skip(view.Page * PageSize).Take(PageSize).ToList();
            view.Rows = session.Rows.Select(row => $"{row.Stack.GetName()} ×{row.Stack.StackSize}").ToList();
        }
        send.SendPacket(view, player);
    }

    private void Show(MateraSnapshot view)
    {
        Close();
        if (string.IsNullOrEmpty(view.Ticket) || view.Reserves.Length != TransplanarState.MateraCategories.Count ||
            client.World.Player?.InventoryManager.ActiveHotbarSlot?.Itemstack?.Item is not MateraContainerItem) return;
        var next = new ContainerDialog(client);
        var bounds = ElementBounds.Fixed(0, 0, 420, 376).WithAlignment(EnumDialogArea.CenterMiddle);
        var comp = client.Gui.CreateCompo("retrotale-matera-gui", bounds)
            .AddShadedDialogBG(ElementBounds.Fixed(0, 0, 420, 376), true)
            .AddDialogTitleBar("Jonas' Matera Container", () => client.Event.EnqueueMainThreadTask(Close, "retrotale-matera-close"));
        var font = CairoFont.WhiteSmallText();
        bool Request(int action, int value)
        {
            requests.SendPacket(new MateraRequest { Action = action, Selection = value, Ticket = view.Ticket, Revision = view.Revision });
            return true;
        }
        if (view.Category == -1)
        {
            int started = view.Reserves.Count(x => x > 0);
            comp.AddStaticText($"Completed {view.Reserves.Count(x => x == 500)}/5. Choose a reserve.", font, ElementBounds.Fixed(12, 39, 400, 25));
            for (int i = 0; i < view.Reserves.Length; i++)
            {
                int index = i;
                int y = 72 + i * 40;
                int amount = view.Reserves[i];
                string name = TransplanarState.MateraCategories[i];
                if (amount >= 500 || (started >= 5 && amount == 0))
                    comp.AddStaticText($"{name}   {amount}/500   (locked)", font, ElementBounds.Fixed(16, y, 390, 30));
                else
                    comp.AddSmallButton($"{name}   {amount}/500", () => Request(CategoryAction, index), ElementBounds.Fixed(12, y, 396, 31));
            }
        }
        else if (view.Category >= 0 && view.Category < view.Reserves.Length)
        {
            string name = TransplanarState.MateraCategories[view.Category];
            comp.AddStaticText($"{name}   {view.Reserves[view.Category]}/500. Click a stack to contribute.", font, ElementBounds.Fixed(12, 39, 400, 26));
            if (view.Rows.Count == 0)
                comp.AddStaticText(view.Category == Water
                    ? "No water containers. You can also drop the device in water."
                    : "No eligible stacks in your hotbar or backpacks.", font, ElementBounds.Fixed(12, 77, 398, 48));
            for (int i = 0; i < view.Rows.Count; i++)
            {
                int row = i;
                comp.AddSmallButton(view.Rows[i], () => Request(ContributeAction, row), ElementBounds.Fixed(12, 72 + i * 36, 396, 28));
            }
            comp.AddSmallButton("Categories", () => Request(CategoryAction, -1), ElementBounds.Fixed(12, 334, 111, 28));
            if (view.Page > 0) comp.AddSmallButton("Previous", () => Request(PageAction, view.Page - 1), ElementBounds.Fixed(135, 334, 112, 28));
            if (view.Page + 1 < view.Pages) comp.AddSmallButton("Next", () => Request(PageAction, view.Page + 1), ElementBounds.Fixed(276, 334, 132, 28));
        }
        dialog = next;
        dialog.SingleComposer = comp.Compose();
        dialog.TryOpen();
    }

    internal void QueueGroundTick(EntityItem entity)
    {
        if (server == null) return;
        var data = waterTicks.GetValue(entity, static _ => new WaterTick());
        long now = server.World.ElapsedMilliseconds;
        lock (data)
        {
            if (data.ScheduledAt >= 0 && now - data.ScheduledAt < 250) return;
            data.ScheduledAt = now;
        }
        server.Event.EnqueueMainThreadTask(() => GroundTick(entity, data), "retrotale-matera-water");
    }

    private void GroundTick(EntityItem entity, WaterTick state)
    {
        if (!entity.Alive || !MateraContainerItem.IsDormant(entity.Itemstack)) return;
        long now = server.World.ElapsedMilliseconds;
        double submersionY = entity.Pos.Y + .02;
        var pos = new BlockPos((int)Math.Floor(entity.Pos.X), (int)Math.Floor(submersionY),
            (int)Math.Floor(entity.Pos.Z), entity.Pos.Dimension);
        var block = server.World.BlockAccessor.GetBlock(pos, BlockLayersAccess.Fluid);
        bool wet = (block.LiquidCode is "water" or "saltwater") &&
            submersionY < pos.Y + Math.Min(1, (block.LiquidLevel + 1) / 8d);
        if (!wet) { state.LastSample = -1; state.Fraction = 0; return; }
        var progress = MateraContainerItem.Read(entity.Itemstack);
        if (!progress.CanFill(Water)) { state.LastSample = -1; state.Fraction = 0; return; }
        if (state.LastSample < 0) { state.LastSample = now; return; }
        state.Fraction += Math.Clamp(now - state.LastSample, 0, 1000) * waterRate / 1000d;
        state.LastSample = now;
        int accepted = progress.Contribute(Water, (int)state.Fraction);
        if (accepted <= 0) return;
        state.Fraction -= accepted;
        if (progress.Finished)
        {
            if (MateraContainerItem.Replacement(server.World) is not { } completed) return;
            entity.Itemstack = completed;
        }
        else MateraContainerItem.Store(entity.Itemstack, progress);
        entity.WatchedAttributes.MarkPathDirty("itemstack");
        if (progress.CanFill(Water) && now >= state.NextSound)
        {
            state.NextSound = now + 900;
            var p = entity.Pos;
            server.World.PlaySoundAt(new AssetLocation("game:sounds/effect/water-fill"), p.X, p.InternalY, p.Z, null, false, 12, .5f);
        }
    }
}
