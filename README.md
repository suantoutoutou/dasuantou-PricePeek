# 蒜头物品价格 / dasuantou Price Peek 1.0.0

[下载完整安装包 · Download player ZIP](https://github.com/suantoutoutou/dasuantou-PricePeek/releases/download/v1.0.0/dasuantou-PricePeek-1.0.0.zip) · [English](#english) · [许可 / License](LICENSE.md)

双击物品，悬停「价格」查看商人回收、跳蚤税后收益、购买方案和当前需求。移开鼠标自动收起。

SPT 5.0.x 客户端正式版。关闭游戏，解压 BepInEx 到游戏根目录，覆盖旧版。只保留一个 Suantou.PricePeek.dll。无需服务端插件和 Fika。卸载时删除 BepInEx/plugins/Suantou.PricePeek。

双击已检视的物品，悬停「价格」一栏约 0.14 秒，移开关闭。自动跟随游戏语言，切换语言后重新打开窗口。

- 商人回收只显示当前可用商人中折合卢布出价最高的一位。使用客户端原生回收报价，外币按 SPT 报价表汇率换算。
- 跳蚤市场取同模板现金挂单，排除商人、锁定和物物交换，整包挂单先折单价。每条挂单计一次，偶数取中央两个值的平均。堆叠比较采用中位单价乘数量。另列最低、平均、最高单价及可用的手册价。
- 绿色标出商人回收与跳蚤预计到手中更高的一方。跳蚤到手按中位单价四舍五入到整卢布（最低 1 ₽）乘当前数量，再扣掉游戏原生 PriceCalculator.CalculateTaxPrice 返回的整单手续费。手续费不可用时不标绿。每格按到手净额计算。相同、禁售或缺价时不标绿。跳蚤禁售显示「跳蚤市场   无法出售」。没有挂单时显示「暂无报价」。市场挂单中位数不校正配件或耐久，也不保证当前账号有上架权限。
- 商人购买列出当前已解锁商人的现金与交换选项。同一方案用 + 连接材料。无可用方案显示「无法购买」。未检查玩家是否持有钱或材料。库存会受任务、忠诚度、购买限额和补货影响。查询失败单独提示。
- 首次悬停请求当前服务器的商人库存和市场挂单。库存并发上限 2，结果缓存 60 秒。刚购买、完成任务或补货后可能短暂显示旧价格。服务器改动不同商人汇率或回收规则时请与交易窗口核对。

按首次上架并全部成交估算，不含续期和流拍损失。请以实际上架窗口为准，特别是安装自定义税费模组时。本插件仅查询报价，不上架、扣款或提交费用。

手册参考价来自游戏手册的单件基础定价，仅用于参考，不参与绿色标价。两条灰色分隔线区分商人回收、市场与参考价、商人购买。

## 当前需求

- 当前任务还需（含武器组装的目标枪、放置物品及信标）按已接任务未完成的直接消耗目标计算，扣除已提交进度。单纯寻找、制作、未接任务和未来任务不统计。可选数量为可用该物品满足的多选一需求，不必全部使用该物品。
- 藏身处升级需合计已启用设施从当前等级升至下一级的物品数量，跳过已开工和满级设施，包含前置条件尚未满足的项目。不统计生产配方和后续等级，不扣除仓库现有数量。
- 限战局表示上述数量中明确要求战局中找到的部分。按物品模板统计，未判断具体物品的耐久、改装及其他交付限制。0 表示没有对应需求，资料不完整时显示部分或暂不可用。藏身处升级表缓存 60 秒，重新悬停读取角色进度。

## English

Price Peek is a client-side inspection tooltip for SPT 5.0.x. Fika is optional. Fully close the game and extract BepInEx to the SPT root, overwriting any older version. Keep one DLL only. Client side, no extra server mod required. Hover over PRICE in an examined item's inspection window. Move away to dismiss.

Only the highest available trader bid is shown. Foreign bids use SPT currency rates. The flea median uses cash listings, excludes traders and barter, and normalizes packs. Green marks the better of the trader bid and estimated flea proceeds after the initial listing fee. The median is rounded to whole rubles per unit (minimum 1 ₽), then multiplied by stack size. The game calculates the fee once for the listing. No recommendation is shown if the fee is unavailable. Ties and missing comparisons stay neutral. Listings may differ in condition and attachments. Buying options list available cash and barter offers regardless of what you currently own. Stock and listings are cached for 60 seconds.

The handbook reference is the base value per item. It does not enter the green price comparison. Two gray rules separate the three sections.

Active tasks left counts remaining direct handovers, weapon assemblies, placements and beacons. Find-only objectives are excluded to avoid double counting. Alt. indicates interchangeable targets. Hideout upgrades sums the next stage of enabled areas, excluding construction in progress, without subtracting stash contents. FiR indicates the subset explicitly requiring found-in-raid status. Counts are by template, not individual item eligibility.

## Build and test

.NET SDK 10 with locally generated SPT IL2CPP interop assemblies. Run from the source directory.

~~~powershell
dotnet build PricePeek.csproj -c Release -p:GameDir="C:/SPT"
dotnet run --project tests -c Release
~~~

The default tests use synthetic data. Optional integration checks use local fixtures from an isolated SPT 5.0.1 server. No profiles or game data are included.

Free distribution only. See [LICENSE.md](LICENSE.md) and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
