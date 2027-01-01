# Oxygen Not Included (缺氧) 全物品 1-to-1 单 Token 映射表

本映射表基于缺氧 Wiki / 游戏权威词表自动生成，并经真实 BPE 分词器 **`o200k_base`** 与 **`cl100k_base`** 双重验证：

- **总条目数**：**985** 项（严格 1-to-1 双射，零冲突）
- **单 Token 保证**：每个词带前导空格（`" " + token`）在 `o200k_base` 与 `cl100k_base` 中均严格为 **1 token**
- **无跨格合并**：任意相邻两格 `" " + w1 + " " + w2` 严格为 **2 tokens**
- **保留坐标数字词（不参与物品映射）**：`zero` `one` `two` `three` `four` `five` `six` `seven` `eight` `nine` `ten`

## 分类统计

| 分类 (Category) | 条目数 |
| --- | ---: |
| Meta | 4 |
| Entity | 2 |
| Element | 212 |
| Building | 437 |
| Critter | 74 |
| Plant | 65 |
| Medicine | 9 |
| Industrial | 41 |
| Booster | 19 |
| Food | 84 |
| Ingredient | 3 |
| Spice | 4 |
| Equipment | 31 |

## Meta (4)

| Token | Canonical ID | Wiki English Name | 中文名 | o200k ID | cl100k ID |
| --- | --- | --- | --- | ---: | ---: |
| `fog` | `Fog` | Unrevealed / Fog | 未探索迷雾 | 27011 | 31349 |
| `void` | `Void` | Vacuum / Void | 真空 | 1010 | 742 |
| `empty` | `Empty` | Empty Overlay | 空层 | 8213 | 4384 |
| `span` | `Span` | Multi-cell Footprint Span | 多格建筑占位 | 19861 | 9575 |

## Entity (2)

| Token | Canonical ID | Wiki English Name | 中文名 | o200k ID | cl100k ID |
| --- | --- | --- | --- | ---: | ---: |
| `crew` | `Minion` | Duplicant | 复制人 | 23043 | 13941 |
| `robot` | `BionicMinion` | Bionic Duplicant | 仿生复制人 | 20808 | 12585 |

## Element (212)

| Token | Canonical ID | Wiki English Name | 中文名 | o200k ID | cl100k ID |
| --- | --- | --- | --- | ---: | ---: |
| `this` | `Aerogel` | Aerogel | 气凝胶 | 495 | 420 |
| `algae` | `Algae` | Algae | 藻类 | 110770 | 68951 |
| `aluminum` | `Aluminum` | Aluminum | 铝 | 33790 | 25674 |
| `gas` | `AluminumGas` | Aluminum Gas | 气态铝 | 7322 | 6962 |
| `ore` | `AluminumOre` | Aluminum Ore | 铝矿 | 20279 | 16536 |
| `amber` | `Amber` | Amber | 琥珀 | 111978 | 68705 |
| `basal` | `Basalt` | Basalt | 玄武岩 | 125021 | 80710 |
| `that` | `Bitumen` | Bitumen | 沥青 | 484 | 430 |
| `bleach` | `BleachStone` | Bleach Stone | 漂白石 | 115956 | 83451 |
| `brick` | `Brick` | Brick | 红砖 | 35517 | 25878 |
| `sea` | `Brine` | Brine | 浓盐水 | 9624 | 9581 |
| `with` | `BrineIce` | Brine Ice | 浓盐冰 | 483 | 449 |
| `coal` | `Carbon` | Coal | 煤炭 | 20691 | 11756 |
| `carbon` | `CarbonDioxide` | Carbon Dioxide | 二氧化碳 | 15883 | 12782 |
| `fiber` | `CarbonFibre` | Carbon Fiber | 碳纤维 | 28938 | 24722 |
| `carb` | `CarbonGas` | Carbon Gas | 气态碳 | 41933 | 35872 |
| `cement` | `Cement` | Cement | 水泥 | 28234 | 24532 |
| `mix` | `CementMix` | Cement Mix | 水泥混合料 | 9762 | 6651 |
| `ceramic` | `Ceramic` | Ceramic | 陶瓷 | 48698 | 43124 |
| `liquid` | `Chlorine` | Liquid Chlorine | 液态氯 | 20032 | 14812 |
| `chlorine` | `ChlorineGas` | Chlorine Gas | 氯气 | 130129 | 85206 |
| `return` | `Cinnabar` | Cinnabar Ore | 朱砂矿 | 622 | 471 |
| `clay` | `Clay` | Clay | 粘土 | 50046 | 37148 |
| `from` | `Cobalt` | Cobalt | 钴 | 591 | 505 |
| `class` | `CobaltGas` | Cobalt Gas | 气态钴 | 744 | 538 |
| `public` | `Cobaltite` | Cobalt Ore | 钴矿 | 751 | 586 |
| `composition` | `COMPOSITION` | Composition | 复合物 | 27524 | 18528 |
| `foul` | `ContaminatedOxygen` | Polluted Oxygen | 污染氧 | 69930 | 40884 |
| `copp` | `Copper` | Copper | 铜 | 160740 | 57100 |
| `have` | `CopperGas` | Copper Gas | 气态铜 | 679 | 617 |
| `self` | `Coquina` | Coquina | 壳灰岩 | 1051 | 659 |
| `coral` | `Corallium` | Corallium | 珊瑚质 | 79292 | 53103 |
| `cont` | `Corium` | Corium | 堆芯熔融物 | 836 | 687 |
| `genetic` | `Creature` | Genetic Ooze | 遗传生物软泥 | 32670 | 19465 |
| `crude` | `CrudeOil` | Crude Oil | 原油 | 62968 | 35750 |
| `crushed` | `CrushedIce` | Crushed Ice | 碎冰 | 52894 | 33745 |
| `crush` | `CrushedRock` | Crushed Rock | 碎岩 | 24854 | 5138 |
| `copper` | `Cuprite` | Copper Ore | 铜矿 | 34855 | 24166 |
| `uranium` | `DepletedUranium` | Depleted Uranium | 贫铀 | 102891 | 54944 |
| `diamond` | `Diamond` | Diamond | 钻石 | 36181 | 22996 |
| `dirt` | `Dirt` | Dirt | 泥土 | 34542 | 26351 |
| `polluted` | `DirtyIce` | Polluted Ice | 污染冰 | 182342 | 95869 |
| `mud` | `DirtyWater` | Polluted Water | 污染水 | 13787 | 27275 |
| `electr` | `Electrum` | Electrum | 银金矿 | 14451 | 43906 |
| `enriched` | `EnrichedUranium` | Enriched Uranium | 浓缩铀 | 104655 | 69671 |
| `ethanol` | `Ethanol` | Ethanol | 乙醇 | 98947 | 62772 |
| `will` | `EthanolGas` | Ethanol Gas | 气态乙醇 | 738 | 690 |
| `plywood` | `FabricatedWood` | Plywood | 胶合板 | 128076 | 88998 |
| `fallout` | `Fallout` | Nuclear Fallout | 核尘埃 | 149269 | 65252 |
| `fert` | `Fertilizer` | Fertilizer | 肥料 | 23514 | 21900 |
| `milk` | `FishMilk` | Ovolene | 卵浆 | 20018 | 14403 |
| `frozen` | `FishMilkIce` | Frozen Ovolene | 凝冻卵浆 | 32638 | 20268 |
| `fools` | `FoolsGold` | Pyrite | 黄铁矿 | 165725 | 84742 |
| `fossil` | `Fossil` | Fossil | 化石 | 62949 | 31376 |
| `ink` | `FrozenInk` | Frozen Squid Ink | 凝冻鱿鱼墨汁 | 22045 | 27513 |
| `oil` | `FrozenPhytoOil` | Frozen Phyto Oil | 凝冻植物润滑油 | 7396 | 5707 |
| `fuller` | `Fullerene` | Fullerene | 富勒烯 | 134639 | 88018 |
| `your` | `Galena` | Galena | 方铅矿 | 634 | 701 |
| `glass` | `Glass` | Glass | 玻璃 | 11022 | 9168 |
| `function` | `Gold` | Gold | 金 | 1114 | 734 |
| `gold` | `GoldAmalgam` | Gold Amalgam | 金汞齐 | 8568 | 6761 |
| `const` | `GoldGas` | Gold Gas | 气态金 | 1026 | 738 |
| `granite` | `Granite` | Granite | 花岗岩 | 50173 | 38390 |
| `graphite` | `Graphite` | Graphite | 石墨 | 127765 | 95273 |
| `solid` | `Gunk` | Solid Gunk | 固态粘渣油 | 8785 | 6573 |
| `hard` | `HardPolypropylene` | Plastium | 塑料质 | 3479 | 2653 |
| `helium` | `Helium` | Helium | 氦气 | 175372 | 97607 |
| `hydro` | `Hydrogen` | Hydrogen Gas | 氢气 | 31200 | 17055 |
| `ice` | `Ice` | Ice | 冰 | 14821 | 10054 |
| `rock` | `IgneousRock` | Igneous Rock | 火成岩 | 8707 | 7091 |
| `squid` | `Ink` | Squid Ink | 鱿鱼墨汁 | 182048 | 90275 |
| `else` | `Iridium` | Iridium | 铱 | 1203 | 775 |
| `more` | `IridiumGas` | Iridium Gas | 气态铱 | 945 | 810 |
| `they` | `Iron` | Iron | 铁 | 1023 | 814 |
| `name` | `IronGas` | Iron Gas | 气态铁 | 1308 | 836 |
| `iron` | `IronOre` | Iron Ore | 铁矿 | 17069 | 11245 |
| `resin` | `Isoresin` | Isosap | 异构树液 | 63368 | 54614 |
| `abyss` | `Katairite` | Abyssalite | 深渊晶石 | 194493 | 88314 |
| `latex` | `Latex` | Latex | 胶乳 | 67054 | 45636 |
| `lead` | `Lead` | Lead | 铅 | 4124 | 3063 |
| `true` | `LeadGas` | Lead Gas | 气态铅 | 1343 | 837 |
| `lime` | `Lime` | Lime | 石灰 | 55789 | 42819 |
| `dioxide` | `LiquidCarbonDioxide` | Liquid Carbon Dioxide | 液态二氧化碳 | 70513 | 40589 |
| `liqu` | `LiquidGunk` | Gunk | 粘渣油 | 13459 | 12046 |
| `null` | `LiquidHelium` | Helium | 液态氦 | 1256 | 854 |
| `hydrogen` | `LiquidHydrogen` | Liquid Hydrogen | 液态氢 | 47612 | 35784 |
| `meth` | `LiquidMethane` | Liquid Methane | 液态甲烷 | 31149 | 21747 |
| `oxygen` | `LiquidOxygen` | Liquid Oxygen | 液态氧 | 34398 | 24463 |
| `phosph` | `LiquidPhosphorus` | Liquid Phosphorus | 液态磷 | 43768 | 33088 |
| `propane` | `LiquidPropane` | Liquid Propane | 液态丙烷 | 120704 | 92038 |
| `liquids` | `LiquidSulfur` | Liquid Sulfur | 液态硫 | 93735 | 67849 |
| `their` | `MaficRock` | Mafic Rock | 镁铁质岩 | 1043 | 872 |
| `magma` | `Magma` | Magma | 岩浆 | 137558 | 64605 |
| `mercury` | `Mercury` | Mercury | 汞 | 88931 | 51852 |
| `merc` | `MercuryGas` | Mercury Gas | 汞蒸气 | 10687 | 16888 |
| `methane` | `Methane` | Natural Gas | 天然气 | 128352 | 61083 |
| `private` | `Milk` | Brackene | 咸乳 | 1249 | 879 |
| `fat` | `MilkFat` | Brackwax | 咸乳蜡 | 9089 | 8834 |
| `froze` | `MilkIce` | Frozen Brackene | 凝冻咸乳 | 194142 | 90109 |
| `molt` | `MoltenAluminum` | Molten Aluminum | 熔融铝 | 45559 | 91439 |
| `time` | `MoltenCarbon` | Liquid Carbon | 熔融碳 | 1058 | 892 |
| `which` | `MoltenCobalt` | Molten Cobalt | 熔融钴 | 1118 | 902 |
| `false` | `MoltenCopper` | Molten Copper | 熔融铜 | 1485 | 905 |
| `value` | `MoltenGlass` | Molten Glass | 熔融玻璃 | 1432 | 907 |
| `about` | `MoltenGold` | Molten Gold | 熔融金 | 1078 | 922 |
| `string` | `MoltenIridium` | Molten Iridium | 熔融铱 | 1621 | 925 |
| `type` | `MoltenIron` | Molten Iron | 熔融铁 | 1490 | 955 |
| `part` | `MoltenLead` | Molten Lead | 熔融铅 | 997 | 961 |
| `nickel` | `MoltenNickel` | Molten Nickel | 熔融镍 | 75840 | 52349 |
| `work` | `MoltenNiobium` | Molten Niobium | 熔融铌 | 1101 | 990 |
| `when` | `MoltenSalt` | Molten Salt | 熔融盐 | 1261 | 994 |
| `other` | `MoltenSteel` | Molten Steel | 熔融钢 | 1273 | 1023 |
| `been` | `MoltenSucrose` | Liquid Sucrose | 熔融蔗糖 | 1339 | 1027 |
| `synthesis` | `MoltenSyngas` | Molten Synthesis Gas | 熔融合成气 | 56188 | 39975 |
| `tung` | `MoltenTungsten` | Molten Tungsten | 熔融钨 | 33225 | 85307 |
| `were` | `MoltenUranium` | Liquid Uranium | 熔融铀 | 1504 | 1051 |
| `zinc` | `MoltenZinc` | Molten Zinc | 熔融锌 | 58602 | 49601 |
| `file` | `Mucus` | Mucin | 粘蛋白 | 1974 | 1052 |
| `would` | `Mud` | Mud | 泥巴 | 1481 | 1053 |
| `pollut` | `MurkyBrine` | Polluted Brine | 污染浓盐水 | 102596 | 71134 |
| `poll` | `MurkyBrineIce` | Polluted Brine Ice | 污染浓盐冰 | 12854 | 7230 |
| `year` | `Naphtha` | Liquid Naphtha | 液态石脑油 | 1284 | 1060 |
| `natural` | `NaturalResin` | Resin | 树脂 | 6247 | 5933 |
| `natur` | `NaturalSolidResin` | Solid Resin | 固态树脂 | 4879 | 14818 |
| `nick` | `Nickel` | Nickel | 镍 | 26479 | 16370 |
| `some` | `NickelGas` | Nickel Gas | 气态镍 | 1236 | 1063 |
| `there` | `NickelOre` | Nickel Ore | 镍矿 | 1354 | 1070 |
| `said` | `Niobium` | Niobium | 铌 | 2059 | 1071 |
| `comm` | `NiobiumGas` | Niobium Gas | 气态铌 | 1394 | 1081 |
| `waste` | `NuclearWaste` | Liquid Nuclear Waste | 液态核废料 | 13173 | 12571 |
| `lava` | `Obsidian` | Obsidian | 黑曜石 | 23556 | 58668 |
| `air` | `Oxygen` | Oxygen | 氧气 | 3693 | 3805 |
| `oxide` | `OxyRock` | Oxylite | 氧石 | 64480 | 51180 |
| `gum` | `PalmWood` | Gum Wood | 粘胶木材 | 30282 | 42365 |
| `pearl` | `Pearl` | Pearl | 珍珠 | 100121 | 70723 |
| `like` | `Peat` | Peat | 泥炭 | 1299 | 1093 |
| `petrol` | `Petroleum` | Petroleum | 石油 | 66797 | 58183 |
| `phosphate` | `PhosphateNodules` | Phosphate Nodules | 磷酸盐结晶 | 116820 | 79106 |
| `also` | `Phosphorite` | Phosphorite | 磷矿 | 1217 | 1101 |
| `refined` | `Phosphorus` | Refined Phosphorus | 精炼磷 | 54969 | 38291 |
| `than` | `PhosphorusGas` | Phosphorus Gas | 气态磷 | 1572 | 1109 |
| `static` | `PhytoOil` | Phyto Oil | 植物润滑油 | 1633 | 1118 |
| `plastic` | `Polypropylene` | Plastic | 塑料 | 15322 | 12466 |
| `prop` | `Propane` | Propane Gas | 丙烷 | 5892 | 2047 |
| `radi` | `Radium` | Radium | 镭 | 14041 | 12164 |
| `refine` | `RefinedCarbon` | Refined Carbon | 精炼碳 | 76644 | 46464 |
| `lipid` | `RefinedLipid` | Biodiesel | 生物柴油 | 104828 | 68700 |
| `just` | `Regolith` | Regolith | 浮土 | 1327 | 1120 |
| `sap` | `Resin` | Sap | 树液 | 21139 | 35735 |
| `result` | `RockGas` | Rock Gas | 气态岩 | 1534 | 1121 |
| `rubber` | `Rubber` | Rubber | 橡胶 | 29993 | 23506 |
| `rust` | `Rust` | Rust | 铁锈 | 20294 | 23941 |
| `salt` | `Salt` | Salt | 盐 | 16345 | 12290 |
| `them` | `SaltGas` | Salt Gas | 气态盐 | 1373 | 1124 |
| `saline` | `SaltWater` | Salt Water | 盐水 | 167048 | 99107 |
| `sand` | `Sand` | Sand | 沙子 | 10749 | 9462 |
| `into` | `SandCement` | Sand Cement | 砂水泥 | 1511 | 1139 |
| `stone` | `SandStone` | Sandstone | 砂岩 | 14352 | 9998 |
| `shale` | `SedimentaryRock` | Sedimentary Rock | 沉积岩 | 157226 | 75105 |
| `what` | `Shale` | Shale | 页岩 | 1412 | 1148 |
| `list` | `SiltStone` | Siltstone | 粉砂岩 | 1562 | 1160 |
| `slab` | `Slabs` | Building Slab | 建筑板材 | 63557 | 55791 |
| `mold` | `SlimeMold` | Slime | 菌泥 | 24575 | 29561 |
| `snow` | `Snow` | Snow | 雪 | 15214 | 12056 |
| `case` | `SolidCarbonDioxide` | Solid Carbon Dioxide | 固态二氧化碳 | 1890 | 1162 |
| `chlor` | `SolidChlorine` | Solid Chlorine | 固态氯 | 52492 | 37833 |
| `first` | `SolidCrudeOil` | Solid Crude Oil | 固态原油 | 1577 | 1176 |
| `import` | `SolidEthanol` | Solid Ethanol | 固态乙醇 | 1588 | 1179 |
| `hydr` | `SolidHydrogen` | Solid Hydrogen | 固态氢 | 57551 | 45705 |
| `char` | `SolidMercury` | Mercury | 固态汞 | 1826 | 1181 |
| `only` | `SolidMethane` | Solid Methane | 固态甲烷 | 1606 | 1193 |
| `print` | `SolidMucus` | Frozen Mucin | 凝冻粘蛋白 | 2123 | 1194 |
| `back` | `SolidNaphtha` | Solid Naphtha | 固态石脑油 | 1602 | 1203 |
| `nuclear` | `SolidNuclearWaste` | Solid Nuclear Waste | 固态核废料 | 22614 | 11499 |
| `need` | `SolidOxygen` | Solid Oxygen | 固态氧 | 1309 | 1205 |
| `petroleum` | `SolidPetroleum` | Solid Petroleum | 固态石油 | 86455 | 60063 |
| `start` | `SolidPropane` | Solid Propane | 固态丙烷 | 1604 | 1212 |
| `solids` | `SolidResin` | Solid Sap | 固态树液 | 114919 | 82486 |
| `super` | `SolidSuperCoolant` | Solid Super Coolant | 固态超级冷却剂 | 2539 | 2307 |
| `synthes` | `SolidSyngas` | Solid Synthesis Gas | 固态合成气 | 81884 | 52389 |
| `gel` | `SolidViscoGel` | Solid Visco-Gel | 固态粘性凝胶 | 8063 | 18316 |
| `sour` | `SourGas` | Sour Gas | 高硫天然气 | 22918 | 20897 |
| `packed` | `StableSnow` | Packed | 紧压雪 | 26553 | 19937 |
| `steam` | `Steam` | Steam | 蒸汽 | 29922 | 20930 |
| `steel` | `Steel` | Steel | 钢 | 13316 | 9699 |
| `user` | `SteelGas` | Steel Gas | 气态钢 | 1825 | 1217 |
| `then` | `Sucrose` | Sucrose | 蔗糖 | 1815 | 1243 |
| `sugar` | `SugarWater` | Nectar | 花蜜 | 15338 | 13465 |
| `sulfur` | `Sulfur` | Sulfur | 硫 | 101145 | 72591 |
| `sulf` | `SulfurGas` | Sulfur Gas | 硫蒸气 | 73480 | 40769 |
| `coolant` | `SuperCoolant` | Super Coolant | 超级冷却剂 | 135611 | 97870 |
| `cool` | `SuperCoolantGas` | Super Coolant Gas | 气态超级冷却剂 | 8157 | 7155 |
| `people` | `SuperInsulator` | Insulite | 隔热质 | 1665 | 1274 |
| `synth` | `Syngas` | Synthesis Gas | 合成气 | 27030 | 43998 |
| `tall` | `Tallow` | Tallow | 动物油脂 | 19766 | 16615 |
| `temp` | `TempConductorSolid` | Thermium | 导热质 | 5484 | 2798 |
| `toxic` | `ToxicMud` | Polluted Mud | 污染泥 | 32687 | 21503 |
| `slime` | `ToxicSand` | Polluted Dirt | 污染土 | 168619 | 78944 |
| `should` | `Tungsten` | Tungsten | 钨 | 1757 | 1288 |
| `test` | `TungstenGas` | Tungsten Gas | 气态钨 | 1746 | 1296 |
| `neutron` | `Unobtanium` | Neutronium | 中子质 | 107935 | 73404 |
| `make` | `UraniumOre` | Uranium Ore | 铀矿 | 1520 | 1304 |
| `vacuum` | `Vacuum` | Vacuum | 真空 | 37598 | 29302 |
| `fluid` | `ViscoGel` | Visco-Gel Fluid | 粘性凝胶流体 | 23948 | 15962 |
| `after` | `Void` | Void | 虚空 | 1934 | 1306 |
| `water` | `Water` | Water | 水 | 3411 | 3090 |
| `wolf` | `Wolframite` | Wolframite | 黑钨矿 | 66316 | 37642 |
| `wood` | `WoodLog` | Wood | 木材 | 9297 | 7732 |
| `yellow` | `Yellowcake` | Yellowcake | 黄饼 | 19691 | 14071 |
| `right` | `Zinc` | Zinc | 锌 | 1849 | 1314 |
| `long` | `ZincGas` | Zinc Gas | 气态锌 | 1701 | 1317 |
| `array` | `ZincOre` | Zinc Ore | 锌矿 | 2644 | 1358 |

## Building (437)

| Token | Canonical ID | Wiki English Name | 中文名 | o200k ID | cl100k ID |
| --- | --- | --- | --- | ---: | ---: |
| `advanced` | `AdvancedApothecary` | Advanced Apothecary | 核能配药桌 | 12990 | 11084 |
| `table` | `AdvancedCraftingTable` | Advanced Crafting Table | 焊接台 | 3293 | 2007 |
| `clinic` | `AdvancedDoctorStation` | Disease Clinic | 病诊站 | 37668 | 28913 |
| `center` | `AdvancedResearchCenter` | Advanced Research Center | 超级计算机 | 6170 | 4219 |
| `lure` | `AirborneCreatureLure` | Airborne Critter Lure | 飞行小动物诱惑器 | 99283 | 57683 |
| `condo` | `AirBorneCritterCondo` | Air Borne Critter Condo | 飞行小动物公寓 | 49257 | 44200 |
| `regulator` | `AirConditioner` | Thermo Regulator | 温度调节器 | 69744 | 40704 |
| `filter` | `AirFilter` | Deodorizer | 空气净化器 | 6690 | 4141 |
| `dist` | `AlgaeDistillery` | Algae Distiller | 藻类蒸馏器 | 3601 | 1612 |
| `habitat` | `AlgaeHabitat` | Algae Terrarium | 藻类箱 | 55412 | 39646 |
| `read` | `Apothecary` | Apothecary | 配药桌 | 1729 | 1373 |
| `cabinet` | `ArcadeMachine` | Arcade Cabinet | 游戏机台 | 31090 | 22685 |
| `station` | `ArtifactAnalysisStation` | Artifact Analysis Station | 工艺品分析站 | 11538 | 8216 |
| `module` | `ArtifactCargoBay` | Artifact Transport Module | 工艺品运输舱 | 8827 | 4793 |
| `astronaut` | `AstronautTrainingCenter` | Astronaut Training Center | 太空学员离心机 | 89411 | 47733 |
| `garden` | `AtomicGarden` | Atomic Garden | 原子花园 | 13727 | 13863 |
| `miner` | `AutoMiner` | Auto Miner | 自动采矿机 | 20775 | 48263 |
| `battery` | `Battery` | Battery | 蓄电池 | 15831 | 11863 |
| `medium` | `BatteryMedium` | Jumbo Battery | 巨型蓄电池 | 14093 | 11298 |
| `batter` | `BatteryModule` | Battery Module | 蓄电池舱 | 10814 | 8919 |
| `smart` | `BatterySmart` | Smart Battery | 智能蓄电池 | 8847 | 7941 |
| `chair` | `BeachChair` | Beach Chair | 沙滩椅 | 16540 | 10716 |
| `bed` | `Bed` | Cot | 床铺 | 3737 | 4950 |
| `engine` | `BiodieselEngine` | Biodiesel Engine | 生物柴油引擎 | 6018 | 4817 |
| `cluster` | `BiodieselEngineCluster` | Biodiesel Engine | 生物柴油引擎 | 19723 | 10879 |
| `bottle` | `BottleEmptier` | Bottle Emptier | 液桶排倒器 | 21975 | 16893 |
| `conduit` | `BottleEmptierConduitGas` | Canister Drainer | 气罐抽出器 | 83264 | 77635 |
| `bottled` | `BottleEmptierConduitLiquid` | Bottle Drainer | 液桶抽出器 | 112964 | 72178 |
| `empt` | `BottleEmptierGas` | Canister Emptier | 气罐排倒器 | 97407 | 54169 |
| `bunker` | `BunkerDoor` | Bunker Door | 地堡门 | 168374 | 84772 |
| `bunk` | `BunkerTile` | Bunker Tile | 地堡砖 | 69560 | 46569 |
| `camp` | `Campfire` | Campfire | 柴火炉 | 4466 | 3190 |
| `canvas` | `Canvas` | Blank Canvas | 空白画布 | 16630 | 10247 |
| `portrait` | `CanvasTall` | Portrait Canvas | 肖像画布 | 34416 | 34133 |
| `landscape` | `CanvasWide` | Landscape Canvas | 风景画布 | 23659 | 18921 |
| `bay` | `CargoBay` | Cargo Bay | 货舱 | 17455 | 23542 |
| `large` | `CargoBayCluster` | Large Cargo Bay | 大型货舱 | 4410 | 3544 |
| `carpet` | `CarpetTile` | Carpet Tile | 地毯砖 | 32787 | 28954 |
| `block` | `CeilingFossilSculpture` | Hanging Fossil Block | 垂吊化石雕塑块 | 4355 | 2565 |
| `light` | `CeilingLight` | Ceiling Light | 吸顶灯 | 4207 | 3177 |
| `checkpoint` | `Checkpoint` | Duplicant Checkpoint | 复制人检查站 | 65264 | 30395 |
| `refinery` | `ChemicalRefinery` | Chemical Refinery | 乳化器 | 185516 | 94734 |
| `form` | `Chlorinator` | Chlorinator | 漂白石料斗 | 1625 | 1376 |
| `clothing` | `ClothingAlterationStation` | Clothing Alteration Station | 时装翻新器 | 23190 | 17895 |
| `cloth` | `ClothingFabricator` | Clothing Fabricator | 纺织机 | 15418 | 28392 |
| `telescope` | `ClusterTelescope` | Cluster Telescope | 望远镜 | 121536 | 56925 |
| `enclosed` | `ClusterTelescopeEnclosed` | Cluster Telescope Enclosed | 隔绝式望远镜 | 67364 | 44910 |
| `trans` | `CO2Engine` | Carbon Dioxide Engine | 二氧化碳引擎 | 1643 | 1380 |
| `skim` | `CO2Scrubber` | Carbon Skimmer | 碳素脱离器 | 131865 | 79669 |
| `capsule` | `CommandModule` | Command Capsule | 指挥舱 | 69758 | 48739 |
| `compost` | `Compost` | Compost | 堆肥堆 | 57813 | 57823 |
| `bridge` | `ContactConductivePipeBridge` | Contact Conductive Pipe Bridge | 导热板 | 23273 | 14497 |
| `grill` | `CookingStation` | Electric Grill | 电动烤炉 | 38751 | 40158 |
| `corner` | `CornerMoulding` | Corner Moulding | 边角饰件 | 14194 | 9309 |
| `cosmic` | `CosmicResearchCenter` | Cosmic Research Center | 虚拟天象仪 | 106229 | 55801 |
| `crafting` | `CraftingTable` | Crafting Table | 工作台 | 70558 | 45167 |
| `trap` | `CreatureAirTrap` | Airborne Critter Trap | 飞行小动物陷阱 | 34270 | 23709 |
| `point` | `CreatureDeliveryPoint` | Creature Delivery Point | 小动物放生点 | 2438 | 1486 |
| `feeder` | `CreatureFeeder` | Creature Feeder | 小动物喂食器 | 85227 | 58107 |
| `creature` | `CreatureGroundTrap` | Creature Ground Trap | 小动物陷阱 | 46949 | 17661 |
| `creat` | `CreatureTrap` | Creature Trap | 小动物陷阱 | 4057 | 6184 |
| `caps` | `CrewCapsule` | Crew Capsule | 乘员舱 | 26440 | 19079 |
| `crit` | `CritterCondo` | Critter Condo | 小动物公寓 | 6709 | 4742 |
| `off` | `CritterDropOff` | Critter Drop Off | 小动物放生点 | 1277 | 1022 |
| `up` | `CritterPickUp` | Critter Pick Up | 小动物移取点 | 869 | 709 |
| `crown` | `CrownMoulding` | Crown Moulding | 天花板饰件 | 40029 | 27631 |
| `data` | `DataMiner` | Data Miner | 数据挖掘仪 | 1238 | 828 |
| `shower` | `DecontaminationShower` | Decontamination Shower | 除污淋浴隔间 | 20227 | 17639 |
| `deep` | `Deepfryer` | Deepfryer | 油炸锅 | 8103 | 5655 |
| `want` | `Desalinator` | Desalinator | 脱盐器 | 1682 | 1390 |
| `generator` | `DevGenerator` | Dev Generator | 开发者发电机 | 23989 | 14143 |
| `heater` | `DevHeater` | Dev Heater | 开发者加热器 | 50443 | 43338 |
| `dev` | `DevHEPSpawner` | Dev H E P Spawner | 开发者辐射粒子生成器 | 3947 | 3567 |
| `support` | `DevLifeSupport` | Dev Life Support | 开发者维生器 | 2498 | 1862 |
| `genera` | `DevLightGenerator` | Dev Light Generator | 开发者光源 | 74865 | 84535 |
| `comp` | `DevPumpGas` | Dev Pump Gas | 开发者气泵 | 1050 | 1391 |
| `number` | `DevPumpLiquid` | Dev Pump Liquid | 开发者液泵 | 2086 | 1396 |
| `require` | `DevPumpSolid` | Dev Pump Solid | 开发者固体泵 | 1841 | 1397 |
| `radiation` | `DevRadiationGenerator` | Dev Radiation Generator | 开发者辐射释放器 | 36138 | 25407 |
| `press` | `DiamondPress` | Diamond Press | 钻石压机 | 4989 | 3577 |
| `mess` | `DiningTable` | Mess Table | 小餐桌 | 13017 | 9622 |
| `research` | `DLC1CosmicResearchCenter` | D L C1 Cosmic Research Center | 虚拟天象仪 | 4176 | 3495 |
| `sick` | `DoctorStation` | Sick Bay | 医务站 | 21059 | 14363 |
| `door` | `Door` | Door | 气动门 | 4121 | 6134 |
| `egg` | `EggCracker` | Egg Cracker | 敲蛋桌 | 16102 | 19151 |
| `incub` | `EggIncubator` | Egg Incubator | 孵化器 | 74381 | 49727 |
| `charger` | `ElectrobankCharger` | Electrobank Charger | 移动电源充电机 | 60822 | 45669 |
| `split` | `Electrolyzer` | Electrolyzer | 电解器 | 12648 | 6859 |
| `machine` | `EspressoMachine` | Espresso Machine | 浓缩咖啡机 | 7342 | 5780 |
| `size` | `EthanolDistillery` | Ethanol Distiller | 乙醇蒸馏器 | 2349 | 1404 |
| `mini` | `ExobaseHeadquarters` | Mini-Pod | 迷你舱 | 15065 | 13726 |
| `wall` | `ExteriorWall` | Exterior Wall | 干板墙 | 9688 | 7147 |
| `maker` | `FabricatedWoodMaker` | Fabricated Wood Maker | 胶合板压机 | 33348 | 25214 |
| `window` | `FacilityBackWallWindow` | Facility Back Wall Window | 窗户 | 5734 | 3321 |
| `farm` | `FarmStation` | Farm Station | 农业站 | 11231 | 8961 |
| `where` | `FarmTile` | Farm Tile | 土培砖 | 1919 | 1405 |
| `fertilizer` | `FertilizerMaker` | Fertilizer Synthesizer | 肥料合成器 | 92224 | 65391 |
| `pole` | `FirePole` | Fire Pole | 消防滑杆 | 25059 | 26078 |
| `fish` | `FishDeliveryPoint` | Fish Delivery Point | 鱼类放生点 | 13897 | 7795 |
| `feed` | `FishFeeder` | Fish Feeder | 喂鱼器 | 7685 | 5510 |
| `pick` | `FishPickUp` | Fish Pick Up | 鱼类移取点 | 5230 | 3820 |
| `while` | `FishTrap` | Fish Trap | 捕鱼陷阱 | 2049 | 1418 |
| `lamp` | `FloorLamp` | Floor Lamp | 电灯 | 30390 | 29062 |
| `plate` | `FloorSwitch` | Weight Plate | 压力板 | 14651 | 12235 |
| `vase` | `FlowerVase` | Flower Vase | 花盆 | 70153 | 93484 |
| `hanging` | `FlowerVaseHanging` | Flower Vase Hanging | 垂吊花盆 | 30482 | 21363 |
| `fancy` | `FlowerVaseHangingFancy` | Flower Vase Hanging Fancy | 透明花盆 | 39357 | 27555 |
| `flower` | `FlowerVaseWall` | Flower Vase Wall | 墙壁花盆 | 25811 | 23153 |
| `flush` | `FlushToilet` | Flush Toilet | 抽水马桶 | 37790 | 18698 |
| `bait` | `FlyingCreatureBait` | Airborne Critter Bait | 飞行小动物诱饵 | 68797 | 49160 |
| `food` | `FoodDehydrator` | Food Dehydrator | 脱水机 | 4232 | 3691 |
| `spec` | `FoodRehydrator` | Food Rehydrator | 充水机 | 1755 | 1424 |
| `dig` | `FossilDig` | Fossil Dig | 远古标本 | 3807 | 4170 |
| `sculpture` | `FossilSculpture` | Fossil Block | 化石雕塑块 | 71856 | 51067 |
| `look` | `Gantry` | Gantry | 通行支架 | 1631 | 1427 |
| `bott` | `GasBottler` | Gas Bottler | 气体装罐器 | 14489 | 11176 |
| `cargo` | `GasCargoBay` | Gas Cargo Bay | 气罐货舱 | 25950 | 26735 |
| `could` | `GasCargoBayCluster` | Gas Cargo Bay Cluster | 大型气罐货舱 | 2023 | 1436 |
| `small` | `GasCargoBaySmall` | Gas Cargo Bay Small | 气罐货舱 | 3291 | 2678 |
| `duct` | `GasConduit` | Gas Conduit | 气体管道 | 54820 | 45339 |
| `brid` | `GasConduitBridge` | Gas Conduit Bridge | 气体管桥 | 125061 | 77847 |
| `overflow` | `GasConduitOverflow` | Gas Conduit Overflow | 气体溢流阀 | 28614 | 16891 |
| `flow` | `GasConduitPreferentialFlow` | Gas Conduit Preferential Flow | 优先气流阀 | 7845 | 6530 |
| `radiant` | `GasConduitRadiant` | Gas Conduit Radiant | 导热气体管道 | 109071 | 77443 |
| `filt` | `GasFilter` | Gas Filter | 气体筛选器 | 81367 | 72954 |
| `valve` | `GasLimitValve` | Gas Limit Valve | 气体计量阀 | 39077 | 32530 |
| `know` | `GasLogicValve` | Gas Logic Valve | 气体截断阀 | 1761 | 1440 |
| `hand` | `GasMiniPump` | Gas Mini Pump | 小型气泵 | 1803 | 1450 |
| `membrane` | `GasPermeableMembrane` | Gas Permeable Membrane | 透气砖 | 50162 | 39654 |
| `fan` | `GasPump` | Gas Pump | 气泵 | 6831 | 8571 |
| `reservoir` | `GasReservoir` | Gas Reservoir | 储气库 | 65339 | 45512 |
| `most` | `GasValve` | Gas Valve | 气体调节阀 | 1645 | 1455 |
| `vent` | `GasVent` | Gas Vent | 排气口 | 9869 | 10594 |
| `pressure` | `GasVentHighPressure` | Gas Vent High Pressure | 高压排气口 | 9890 | 7410 |
| `furnace` | `Generator` | Generator | 煤炭发电机 | 67188 | 55564 |
| `generic` | `GenericFabricator` | Generic Fabricator | 全能打印机 | 21081 | 14281 |
| `analysis` | `GeneticAnalysisStation` | Genetic Analysis Station | 植物分析仪 | 8450 | 6492 |
| `tuner` | `GeoTuner` | Geo Tuner | 地质调谐仪 | 160485 | 91795 |
| `jelly` | `GlassCeilingLight` | Glass Jelly Ceiling Light | 玻璃水母吸顶灯 | 81288 | 52441 |
| `exterior` | `GlassExteriorWall` | Glass Exterior Wall | 玻璃背景墙 | 24214 | 28362 |
| `forge` | `GlassForge` | Glass Forge | 玻璃熔炉 | 105002 | 57728 |
| `break` | `GlassTile` | Glass Tile | 窗户砖 | 2338 | 1464 |
| `range` | `GourmetCookingStation` | Gas Range | 燃气灶 | 3352 | 2134 |
| `grave` | `Grave` | Grave | 雅致的纪念碑 | 30607 | 25165 |
| `stall` | `GravitasBathroomStall` | Gravitas Bathroom Stall | 马桶 | 73312 | 43793 |
| `container` | `GravitasContainer` | Gravitas Container | 睡衣储柜 | 9282 | 5593 |
| `grav` | `GravitasCreatureManipulator` | Gravitas Creature Manipulator | 小动物衍变器 | 16970 | 29059 |
| `every` | `GravitasDoor` | Gravitas Door | 庄严科技门 | 1753 | 1475 |
| `lab` | `GravitasLabLight` | Gravitas Lab Light | LED灯 | 9887 | 10278 |
| `pedestal` | `GravitasPedestal` | Gravitas Pedestal | 庄严科技基座 | 157633 | 92755 |
| `extractor` | `GunkEmptier` | Gunk Extractor | 粘渣油提取器 | 128777 | 68572 |
| `space` | `HabitatModuleMedium` | Spacefarer Module | 太空员舱 | 4918 | 3634 |
| `solo` | `HabitatModuleSmall` | Solo Spacefarer Nosecone | 单太空员前锥 | 9947 | 13839 |
| `sanitizer` | `HandSanitizer` | Hand Sanitizer | 手部消毒站 | 148837 | 99196 |
| `pod` | `Headquarters` | Headquarters | 打印舱 | 3155 | 7661 |
| `compressor` | `HeatCompressor` | Heat Compressor | 液体均热器 | 78102 | 59977 |
| `hep` | `HEPBattery` | H E P Battery | 辐射粒子蓄存器 | 60812 | 80445 |
| `error` | `HEPBridgeTile` | H E P Bridge Tile | 辐射粒子接合板 | 2915 | 1493 |
| `text` | `HEPEngine` | Radbolt Engine | 辐射粒子引擎 | 2201 | 1495 |
| `high` | `HighEnergyParticleRedirector` | High Energy Particle Redirector | 辐射粒子变向器 | 1932 | 1579 |
| `energy` | `HighEnergyParticleSpawner` | High Energy Particle Spawner | 辐射粒子发生器 | 5954 | 4907 |
| `watt` | `HighWattageWire` | High Wattage Wire | 高负荷电线 | 91881 | 67272 |
| `headquarters` | `HijackedHeadquarters` | Hijacked Headquarters | 打印截能仪 | 50003 | 26097 |
| `tub` | `HotTub` | Hot Tub | 热水浴缸 | 13745 | 15286 |
| `cups` | `HushaCups` | Husha Cups | 静杯花 | 38646 | 26446 |
| `original` | `HushBugPlantOriginal` | Hush Bug Plant Original | 静杯花 | 4756 | 4113 |
| `show` | `HydrogenEngine` | Hydrogen Engine | 液氢引擎 | 2356 | 1501 |
| `find` | `HydrogenEngineCluster` | Hydrogen Engine | 液氢引擎 | 1646 | 1505 |
| `gener` | `HydrogenGenerator` | Hydrogen Generator | 氢气发电机 | 2217 | 1803 |
| `current` | `HydroponicFarm` | Hydroponic Farm | 液培砖 | 2208 | 1510 |
| `cooled` | `IceCooledFan` | Ice Cooled Fan | 冰冷风扇 | 100217 | 65410 |
| `kettle` | `IceKettle` | Ice Kettle | 融冰壶 | 121579 | 73418 |
| `mach` | `IceMachine` | Ice Machine | 制冰机 | 4056 | 8002 |
| `sculpt` | `IceSculpture` | Ice Sculpture | 冰雕塑块 | 34050 | 27863 |
| `insulated` | `InsulatedDoor` | Insulated Door | 隔热门 | 109879 | 79379 |
| `condu` | `InsulatedGasConduit` | Insulated Gas Conduit | 隔热气体管道 | 28045 | 76069 |
| `cond` | `InsulatedLiquidConduit` | Insulated Liquid Conduit | 隔热液体管道 | 4664 | 9955 |
| `insulation` | `InsulationTile` | Insulation Tile | 隔热砖 | 56411 | 49117 |
| `item` | `ItemPedestal` | Item Pedestal | 基座 | 2169 | 1537 |
| `jet` | `JetSuitLocker` | Jet Suit Locker | 喷气服存放柜 | 26158 | 17004 |
| `marker` | `JetSuitMarker` | Jet Suit Marker | 喷气服检查站 | 22071 | 11381 |
| `juice` | `Juicer` | Juicer | 榨汁机 | 29915 | 23661 |
| `used` | `KeroseneEngine` | Petroleum Engine | 石油引擎 | 2061 | 1511 |
| `play` | `KeroseneEngineCluster` | Petroleum Engine | 石油引擎 | 2107 | 1514 |
| `help` | `KeroseneEngineClusterSmall` | Small Petroleum Engine | 小型石油引擎 | 1652 | 1520 |
| `these` | `Kiln` | Kiln | 窑炉 | 1879 | 1521 |
| `ladder` | `Ladder` | Ladder | 梯子 | 63451 | 36865 |
| `fast` | `LadderFast` | Ladder Fast | 塑料梯子 | 5661 | 5043 |
| `beacon` | `LandingBeacon` | Landing Beacon | 定位信标 | 103445 | 52402 |
| `larg` | `LargeBackwallFarm` | Large Backwall Farm | 墙壁种植箱 | 5157 | 4143 |
| `disc` | `LargeElectrobankDischarger` | Large Electrobank Discharger | 大型放电器 | 2960 | 2624 |
| `pad` | `LaunchPad` | Launch Pad | 火箭平台 | 11280 | 11262 |
| `suit` | `LeadSuitLocker` | Lead Suit Locker | 铅服存放柜 | 15170 | 7937 |
| `leads` | `LeadSuitMarker` | Lead Suit Marker | 铅服检查站 | 15286 | 11767 |
| `pass` | `LiquidBottler` | Liquid Bottler | 液体装桶器 | 1853 | 1522 |
| `tank` | `LiquidCargoBay` | Liquid Cargo Tank | 液缸货舱 | 16109 | 13192 |
| `down` | `LiquidCargoBayCluster` | Large Liquid Cargo Tank | 大型液缸货舱 | 1917 | 1523 |
| `even` | `LiquidCargoBaySmall` | Liquid Cargo Tank | 液缸货舱 | 1952 | 1524 |
| `thermo` | `LiquidConditioner` | Thermo Aquatuner | 液温调节器 | 166261 | 97247 |
| `pipe` | `LiquidConduit` | Liquid Conduit | 液体管道 | 22906 | 13961 |
| `through` | `LiquidConduitBridge` | Liquid Conduit Bridge | 液体管桥 | 1819 | 1555 |
| `over` | `LiquidConduitOverflow` | Liquid Conduit Overflow | 液体溢流阀 | 1072 | 927 |
| `prefer` | `LiquidConduitPreferentialFlow` | Liquid Conduit Preferential Flow | 优先液流阀 | 7363 | 10932 |
| `last` | `LiquidConduitRadiant` | Liquid Conduit Radiant | 导热液体管道 | 2174 | 1566 |
| `event` | `LiquidCooledFan` | Liquid Cooled Fan | 水冷风扇 | 2104 | 1567 |
| `again` | `LiquidFilter` | Liquid Filter | 液体筛选器 | 2418 | 1578 |
| `fuel` | `LiquidFuelTank` | Liquid Fuel Tank | 液缸燃料舱 | 14827 | 10633 |
| `line` | `LiquidFuelTankCluster` | Large Liquid Fuel Tank | 大型液缸燃料舱 | 2543 | 1584 |
| `heat` | `LiquidHeater` | Liquid Heater | 液体加热器 | 10609 | 8798 |
| `limit` | `LiquidLimitValve` | Liquid Limit Valve | 液体计量阀 | 5967 | 4017 |
| `does` | `LiquidLogicValve` | Liquid Logic Valve | 液体截断阀 | 2226 | 1587 |
| `before` | `LiquidMiniPump` | Liquid Mini Pump | 小型液泵 | 2254 | 1603 |
| `pump` | `LiquidPump` | Liquid Pump | 液泵 | 17128 | 14155 |
| `pumping` | `LiquidPumpingStation` | Liquid Pumping Station | 手压泵 | 85376 | 53226 |
| `reserv` | `LiquidReservoir` | Liquid Reservoir | 储液库 | 6754 | 21887 |
| `because` | `LiquidValve` | Liquid Valve | 液体调节阀 | 2236 | 1606 |
| `drain` | `LiquidVent` | Liquid Vent | 排液口 | 29817 | 24659 |
| `sensor` | `LogicDuplicantSensor` | Logic Duplicant Sensor | 复制人运动传感器 | 18562 | 12271 |
| `gate` | `LogicGateAND` | Logic Gate A N D | 与门 | 27172 | 18618 |
| `buffer` | `LogicGateBUFFER` | Logic Gate B U F F E R | 缓冲门 | 8573 | 4240 |
| `state` | `LogicGateDemultiplexer` | Logic Gate Demultiplexer | 信号分配器 | 2608 | 1614 |
| `cons` | `LogicGateFILTER` | Logic Gate F I L T E R | 过滤门 | 1473 | 1615 |
| `multip` | `LogicGateMultiplexer` | Logic Gate Multiplexer | 信号选择器 | 17524 | 12842 |
| `not` | `LogicGateNOT` | Logic Gate N O T | 非门 | 625 | 539 |
| `or` | `LogicGateOR` | Logic Gate O R | 或门 | 503 | 477 |
| `xor` | `LogicGateXOR` | Logic Gate X O R | 异或门 | 106402 | 55041 |
| `receiver` | `LogicInterasteroidReceiver` | Logic Interasteroid Receiver | 信号接收器 | 25861 | 14291 |
| `sender` | `LogicInterasteroidSender` | Logic Interasteroid Sender | 信号播报器 | 10070 | 4750 |
| `ribbon` | `LogicRibbon` | Logic Ribbon | 信号线组 | 51493 | 45667 |
| `here` | `LogicRibbonBridge` | Logic Ribbon Bridge | 信号线组桥 | 2105 | 1618 |
| `logic` | `LogicWire` | Logic Wire | 信号线 | 18485 | 12496 |
| `final` | `LogicWireBridge` | Logic Wire Bridge | 信号线桥 | 1721 | 1620 |
| `box` | `LonelyMailBox` | Lonely Mail Box | 邮箱 | 5506 | 3830 |
| `house` | `LonelyMinionHouse` | Lonely Minion House | 庄严科技运输集装箱 | 4276 | 3838 |
| `comfy` | `LuxuryBed` | Comfy Bed | 舒适的床 | 57865 | 60421 |
| `shop` | `MachineShop` | Machine Shop | 机械站 | 9100 | 8221 |
| `wheel` | `ManualGenerator` | Manual Generator | 人力发电机 | 18273 | 13587 |
| `manual` | `ManualHighEnergyParticleSpawner` | Manual High Energy Particle Spawner | 人力辐射粒子发生器 | 15203 | 11630 |
| `pres` | `ManualPressureDoor` | Manual Pressure Door | 手动气闸 | 1780 | 1685 |
| `marble` | `MarbleSculpture` | Marble Sculpture | 大理石雕塑块 | 60584 | 42390 |
| `massage` | `MassageTable` | Massage Table | 按摩床 | 16383 | 6378 |
| `sink` | `MassiveHeatSink` | Massive Heat Sink | 反熵热量中和器 | 22834 | 19868 |
| `mechanical` | `MechanicalSurfboard` | Mechanical Surfboard | 机械冲浪板 | 29532 | 22936 |
| `cot` | `MedicalCot` | Triage Cot | 分诊床 | 16258 | 48681 |
| `mega` | `MegaBrainTank` | Mega Brain Tank | 梦境合成仪 | 51455 | 40487 |
| `ceiling` | `MercuryCeilingLight` | Mercury Ceiling Light | 汞吸顶灯 | 32727 | 22959 |
| `mesh` | `MeshTile` | Mesh Tile | 网格砖 | 22212 | 11546 |
| `metal` | `MetalRefinery` | Metal Refinery | 金属精炼器 | 11002 | 9501 |
| `metals` | `MetalSculpture` | Metal Sculpture | 金属雕塑块 | 44037 | 37182 |
| `meta` | `MetalTile` | Metal Tile | 金属砖 | 14732 | 8999 |
| `gene` | `MethaneGenerator` | Methane Generator | 天然气发电机 | 19546 | 15207 |
| `micro` | `MicrobeMusher` | Microbe Musher | 食物压制器 | 10449 | 8162 |
| `separator` | `MilkFatSeparator` | Milk Fat Separator | 提炼器 | 50653 | 25829 |
| `very` | `MilkFeeder` | Milk Feeder | 小动物直饮器 | 1869 | 1633 |
| `stati` | `MilkingStation` | Milking Station | 挤奶站 | 82649 | 96977 |
| `model` | `MilkPress` | Milk Press | 植物粉碎机 | 2359 | 1646 |
| `ox` | `MineralDeoxidizer` | Mineral Deoxidizer | 氧气扩散器 | 20241 | 19488 |
| `call` | `MiniFridge` | Mini Fridge | 小型冰箱 | 2421 | 1650 |
| `missile` | `MissileFabricator` | Missile Fabricator | 爆破弹组装机 | 73870 | 26290 |
| `launcher` | `MissileLauncher` | Missile Launcher | 流星爆破炮 | 109963 | 47549 |
| `control` | `MissionControl` | Mission Control | 航天指挥站 | 3580 | 2585 |
| `mission` | `MissionControlCluster` | Mission Control Cluster | 航天指挥站 | 12093 | 9131 |
| `modular` | `ModularLaunchpadPortBridge` | Modular Launchpad Port Bridge | 火箭端口延伸桥 | 61198 | 44993 |
| `port` | `ModularLaunchpadPortGas` | Modular Launchpad Port Gas | 火箭端口气体装载器 | 3135 | 2700 |
| `unload` | `ModularLaunchpadPortGasUnloader` | Modular Launchpad Port Gas Unloader | 火箭端口气体卸载器 | 108010 | 63814 |
| `launch` | `ModularLaunchpadPortLiquid` | Modular Launchpad Port Liquid | 火箭端口液体装载器 | 11542 | 7195 |
| `object` | `ModularLaunchpadPortLiquidUnloader` | Modular Launchpad Port Liquid Unloader | 火箭端口液体卸载器 | 2817 | 1665 |
| `years` | `ModularLaunchpadPortSolid` | Modular Launchpad Port Solid | 火箭端口固体装载器 | 2101 | 1667 |
| `java` | `ModularLaunchpadPortSolidUnloader` | Modular Launchpad Port Solid Unloader | 火箭端口固体卸载器 | 1557 | 1674 |
| `bottom` | `MonumentBottom` | Monument Bottom | 丰碑底基 | 8725 | 5740 |
| `middle` | `MonumentMiddle` | Monument Middle | 丰碑中段 | 10006 | 6278 |
| `top` | `MonumentTop` | Monument Top | 丰碑顶部 | 2344 | 1948 |
| `morb` | `MorbRoverMaker` | Morb Rover Maker | 生机组构仪 | 112409 | 93144 |
| `mould` | `MouldingTile` | Moulding Tile | 镶边砖 | 74954 | 51370 |
| `communal` | `MultiMinionDiningTable` | Communal Table | 公用餐桌 | 89970 | 57937 |
| `muss` | `Mussel_Sprout_Original` | Mussel_ Sprout_ Original | 贻贝芽 | 16751 | 36241 |
| `origin` | `MusselSproutOriginal` | Mussel Sprout Original | 贻贝芽 | 12839 | 6371 |
| `basic` | `NoseconeBasic` | Basic Nosecone | 基础前锥 | 9439 | 6913 |
| `harvest` | `NoseconeHarvest` | Drillcone | 钻头前锥 | 34061 | 24322 |
| `reactor` | `NuclearReactor` | Nuclear Reactor | 研究性反应堆 | 62939 | 38729 |
| `nucle` | `NuclearResearchCenter` | Nuclear Research Center | 材料研究终端 | 47081 | 31484 |
| `dispenser` | `ObjectDispenser` | Object Dispenser | 自动卸物箱 | 141311 | 100227 |
| `changer` | `OilChanger` | Lubrication Station | 润滑站 | 47099 | 62439 |
| `refin` | `OilRefinery` | Oil Refinery | 原油精炼器 | 46546 | 60796 |
| `cap` | `OilWellCap` | Oil Well Cap | 油井 | 2328 | 2107 |
| `orbital` | `OrbitalCargoModule` | Orbital Cargo Module | 环轨货舱 | 132498 | 65691 |
| `orbit` | `OrbitalResearchCenter` | Orbital Research Center | 轨道数据收集实验仪 | 61353 | 27605 |
| `ores` | `OreScrubber` | Ore Scrubber | 矿石洗涤器 | 110756 | 76158 |
| `toilet` | `Outhouse` | Outhouse | 户外厕所 | 30113 | 27306 |
| `oxid` | `OxidizerTank` | Solid Oxidizer Tank | 固体氧化剂舱 | 45266 | 36172 |
| `view` | `OxidizerTankCluster` | Large Solid Oxidizer Tank | 大型固体氧化剂舱 | 2325 | 1684 |
| `many` | `OxidizerTankLiquid` | Liquid Oxidizer Tank | 液体氧化剂舱 | 1991 | 1690 |
| `being` | `OxidizerTankLiquidCluster` | Liquid Oxidizer Tank | 液体氧化剂舱 | 2447 | 1694 |
| `mask` | `OxygenMaskLocker` | Oxygen Mask Locker | 氧气面罩存放柜 | 10910 | 7056 |
| `mark` | `OxygenMaskMarker` | Oxygen Mask Marker | 氧气面罩检查站 | 1983 | 1906 |
| `stat` | `OxygenMaskStation` | Oxygen Mask Station | 氧气面罩站 | 1085 | 2863 |
| `good` | `OxyliteRefinery` | Oxylite Refinery | 氧石精炼炉 | 1899 | 1695 |
| `using` | `Oxysconce` | Oxylite Sconce | 氧石烛台 | 2360 | 1701 |
| `sign` | `ParkSign` | Park Sign | 公园标识 | 2232 | 1879 |
| `stud` | `PeatGenerator` | Peat Generator | 泥炭燃烧器 | 1864 | 1707 |
| `request` | `PetroleumGenerator` | Petroleum Generator | 石油发电机 | 2616 | 1715 |
| `phon` | `Phonobox` | Jukebot | 点唱机器人 | 82229 | 51923 |
| `pioneer` | `PioneerModule` | Trailblazer Module | 先锋舱 | 79894 | 54047 |
| `plant` | `PlanterBox` | Planter Box | 种植箱 | 6804 | 6136 |
| `plast` | `PlasticTile` | Plastic Tile | 塑料砖 | 30705 | 88247 |
| `showroom` | `POIDlc2ShowroomDoor` | P O I Dlc2 Showroom Door | 展厅门 | 82719 | 87235 |
| `facility` | `POIFacilityDoor` | P O I Facility Door | 大厅门 | 16459 | 12764 |
| `polymer` | `Polymerizer` | Polymerizer | 聚合物压塑器 | 52756 | 47393 |
| `power` | `PowerControlStation` | Power Control Station | 电控站 | 3470 | 2410 |
| `transformer` | `PowerTransformer` | Power Transformer | 大型变压器 | 59595 | 43678 |
| `transf` | `PowerTransformerSmall` | Power Transformer Small | 变压器 | 25520 | 20429 |
| `child` | `PressureDoor` | Pressure Door | 机械气闸 | 2320 | 1716 |
| `beach` | `PropBeachChair` | Tattered Beach Chair | 破旧的沙滩椅 | 11334 | 11573 |
| `param` | `PropGravitasLabWall` | Prop Gravitas Lab Wall | 实验室墙面 | 3802 | 1719 |
| `wind` | `PropGravitasLabWindow` | Prop Gravitas Lab Window | 实验室窗户 | 11215 | 10160 |
| `horizontal` | `PropGravitasLabWindowHorizontal` | Prop Gravitas Lab Window Horizontal | 实验室窗户 | 25511 | 16600 |
| `echo` | `PropGravitasWall` | Prop Gravitas Wall | 墙面 | 3713 | 1722 |
| `purple` | `PropGravitasWallPurple` | Prop Gravitas Wall Purple | 墙面 | 37896 | 25977 |
| `diagonal` | `PropGravitasWallPurpleWhiteDiagonal` | Prop Gravitas Wall Purple White Diagonal | 墙面 | 71638 | 38336 |
| `person` | `RadiationLight` | Radiation Light | 辐射灯 | 1647 | 1732 |
| `gun` | `RailGun` | Rail Gun | 星际发射器 | 14744 | 6166 |
| `opener` | `RailGunPayloadOpener` | Rail Gun Payload Opener | 载货拆包器 | 63248 | 36253 |
| `ranch` | `RanchStation` | Ranch Station | 梳理站 | 55782 | 39161 |
| `ration` | `RationBox` | Ration Box | 口粮箱 | 74749 | 66901 |
| `reef` | `ReefGenerator` | Reef Generator | 潮汐涡轮机 | 119837 | 71145 |
| `fridge` | `Refrigerator` | Refrigerator | 冰箱 | 44820 | 38681 |
| `bench` | `ResearchCenter` | Research Center | 研究站 | 22856 | 13731 |
| `style` | `ResearchClusterModule` | Research Module | 研究舱 | 2713 | 1742 |
| `method` | `ResearchModule` | Research Module | 研究舱 | 2595 | 1749 |
| `reset` | `ResetSkillsStation` | Reset Skills Station | 技能涤除器 | 12820 | 7738 |
| `pilot` | `RoboPilotCommandModule` | Robo-Pilot Capsule | 机器驾驶舱 | 28530 | 18178 |
| `expect` | `RoboPilotModule` | Robo-Pilot Module | 机器驾驶舱 | 2665 | 1755 |
| `crusher` | `RockCrusher` | Rock Crusher | 碎石机 | 12567 | 7965 |
| `rocket` | `RocketEnvelopeWindowTile` | Rocket Window | 火箭窗户 | 58605 | 25294 |
| `fitting` | `RocketInteriorGasInput` | Gas Intake Fitting | 气体输入配件 | 38938 | 27442 |
| `interior` | `RocketInteriorGasInputPort` | Rocket Interior Gas Input Port | 太空员舱气体输入端口 | 13878 | 15135 |
| `output` | `RocketInteriorGasOutput` | Gas Output Fitting | 气体输出配件 | 4733 | 2612 |
| `inter` | `RocketInteriorGasOutputPort` | Rocket Interior Gas Output Port | 太空员舱气体输出端口 | 993 | 958 |
| `intake` | `RocketInteriorLiquidInput` | Liquid Intake Fitting | 液体输入配件 | 37036 | 23730 |
| `input` | `RocketInteriorLiquidInputPort` | Rocket Interior Liquid Input Port | 太空员舱液体输入端口 | 3422 | 1988 |
| `inte` | `RocketInteriorLiquidOutput` | Liquid Output Fitting | 液体输出配件 | 4477 | 29387 |
| `prot` | `RocketInteriorLiquidOutputPort` | Rocket Interior Liquid Output Port | 太空员舱液体输出端口 | 16292 | 1760 |
| `outlet` | `RocketInteriorPowerPlug` | Power Outlet Fitting | 电源插座配件 | 36978 | 27487 |
| `conveyor` | `RocketInteriorSolidInput` | Conveyor Receptacle Fitting | 运输存放配件 | 73195 | 50241 |
| `loader` | `RocketInteriorSolidOutput` | Conveyor Loader Fitting | 运输装载配件 | 30470 | 16432 |
| `found` | `RocketWallTile` | Rocket Wall | 火箭墙体 | 2491 | 1766 |
| `role` | `RoleStation` | Role Station | 技能公示板 | 5430 | 3560 |
| `post` | `RubberMaker` | Rubber Maker | 硫化器 | 1926 | 1772 |
| `such` | `RustDeoxidizer` | Rust Deoxidizer | 铁锈脱氧机 | 2238 | 1778 |
| `sauna` | `Sauna` | Sauna | 桑拿房 | 59027 | 47958 |
| `scanner` | `ScannerModule` | Cartographic Module | 制图舱 | 30686 | 21438 |
| `rover` | `ScoutModule` | Rover's Module | 侦察舱 | 146148 | 62352 |
| `think` | `Sculpture` | Sculpture | 大型雕塑块 | 2411 | 1781 |
| `lettuce` | `SeaLettuce_Original` | Sea Lettuce_ Original | 水草 | 113622 | 71655 |
| `seal` | `SeaLettuceOriginal` | Sea Lettuce Original | 水草 | 30803 | 26418 |
| `shear` | `ShearingStation` | Shearing Station | 修剪站 | 97037 | 65344 |
| `shelf` | `Shelf` | Display Shelf | 陈列架 | 40978 | 28745 |
| `differ` | `SludgePress` | Sludge Press | 泥浆分离器 | 2171 | 1782 |
| `electro` | `SmallElectrobankDischarger` | Small Electrobank Discharger | 袖珍放电器 | 29674 | 25396 |
| `much` | `SmallOxidizerTank` | Small Solid Oxidizer Tank | 小型固体氧化剂舱 | 2009 | 1790 |
| `http` | `SmallSculpture` | Small Sculpture | 雕塑块 | 3958 | 1795 |
| `smoker` | `Smoker` | Smoker | 熏炉 | 123587 | 78320 |
| `count` | `SnowTile` | Snow Tile | 雪砖 | 3605 | 1797 |
| `fountain` | `SodaFountain` | Soda Fountain | 汽水机 | 93262 | 57713 |
| `orig` | `Sodicane_Original` | Sodicane_ Original | 咸蔗 | 17481 | 2780 |
| `inst` | `SodicaneOriginal` | Sodicane Original | 咸蔗 | 1710 | 1798 |
| `panel` | `SolarPanel` | Solar Panel | 太阳能板 | 10408 | 7090 |
| `solar` | `SolarPanelModule` | Solar Panel Module | 太阳能舱 | 17624 | 13238 |
| `booster` | `SolidBooster` | Solid Booster | 固体燃料推进器 | 72880 | 57532 |
| `carg` | `SolidCargoBaySmall` | Cargo Bay | 货舱 | 40999 | 62762 |
| `rail` | `SolidConduit` | Solid Conduit | 运输轨道 | 21665 | 13881 |
| `check` | `SolidConduitBridge` | Solid Conduit Bridge | 运输轨桥 | 2371 | 1817 |
| `inbox` | `SolidConduitInbox` | Solid Conduit Inbox | 运输装载器 | 39352 | 23732 |
| `open` | `SolidConduitOutbox` | Solid Conduit Outbox | 运输存放器 | 2494 | 1825 |
| `next` | `SolidFilter` | Solid Filter | 固体筛选器 | 2613 | 1828 |
| `follow` | `SolidLimitValve` | Solid Limit Valve | 轨道计量器 | 2622 | 1833 |
| `includ` | `SolidLogicValve` | Solid Logic Valve | 轨道截断器 | 2200 | 1836 |
| `arm` | `SolidTransferArm` | Solid Transfer Arm | 自动清扫器 | 10454 | 6916 |
| `href` | `SolidVent` | Solid Vent | 轨道滑槽 | 3730 | 1839 |
| `spac` | `SpaceHeater` | Space Heater | 空间加热器 | 119116 | 100108 |
| `biological` | `SpecialCargoBay` | Biological Cargo Bay | 生物货舱 | 36598 | 24156 |
| `special` | `SpecialCargoBayCluster` | Critter Cargo Bay | 小动物货舱 | 3582 | 3361 |
| `grinder` | `SpiceGrinder` | Spice Grinder | 香料研磨器 | 71282 | 46641 |
| `bool` | `SteamEngine` | Steam Engine | 蒸汽引擎 | 3792 | 1845 |
| `game` | `SteamEngineCluster` | Steam Engine Cluster | 蒸汽引擎 | 2813 | 1847 |
| `turbine` | `SteamTurbine` | Steam Turbine | [弃用] 蒸汽涡轮机 | 85937 | 66270 |
| `locker` | `StorageLocker` | Storage Locker | 存储箱 | 66293 | 35779 |
| `storage` | `StorageLockerSmart` | Storage Locker Smart | 智能存储箱 | 7928 | 5942 |
| `stor` | `StorageTile` | Storage Tile | 存储砖 | 21232 | 34789 |
| `path` | `SublimationStation` | Sublimation Station | 升华站 | 3104 | 1853 |
| `each` | `SugarEngine` | Sugar Engine | 糖素引擎 | 2454 | 1855 |
| `fabric` | `SuitFabricator` | Suit Fabricator | 太空服锻造台 | 10765 | 13354 |
| `lock` | `SuitLocker` | Suit Locker | 气压服存放柜 | 8109 | 5409 |
| `those` | `SuitMarker` | Suit Marker | 气压服检查站 | 2617 | 1884 |
| `sun` | `SunLamp` | Sun Lamp | 日光灯 | 7334 | 7160 |
| `system` | `SupermaterialRefinery` | Supermaterial Refinery | 分子熔炉 | 2420 | 1887 |
| `bar` | `SushiBar` | Sushi Bar | 寿司台 | 3608 | 3703 |
| `sweep` | `SweepBotStation` | Sweep Bot Station | 扫扫基站 | 40752 | 24021 |
| `phone` | `Telephone` | Party Line Phone | 共线电话 | 5714 | 4641 |
| `tele` | `TeleportalPad` | Teleporter Pad | 传送台 | 5443 | 8122 |
| `telesc` | `Telescope` | Telescope | 望远镜 | 109816 | 78513 |
| `temporal` | `TemporalTearOpener` | Temporal Tear Opener | 时间裂口开放器 | 50466 | 37015 |
| `thermal` | `ThermalBlock` | Thermal Block | 变温板 | 35031 | 29487 |
| `tile` | `Tile` | Tile | 砖块 | 17664 | 10228 |
| `sight` | `TouristModule` | Sight-Seeing Module | 观光舱 | 21832 | 14254 |
| `tube` | `TravelTube` | Travel Tube | 运载管道 | 22143 | 14019 |
| `entrance` | `TravelTubeEntrance` | Travel Tube Entrance | 运载管道入口 | 27326 | 20396 |
| `travel` | `TravelTubeWallBridge` | Travel Tube Wall Bridge | 运载管道渡口 | 6410 | 5944 |
| `underwater` | `UnderwaterBreathingStation` | Underwater Breathing Station | 呼吸站 | 82900 | 46474 |
| `under` | `UnderwaterCritterCondo` | Underwater Critter Condo | 水生小动物公寓 | 1641 | 1234 |
| `unde` | `UnderwaterMilkFeeder` | Underwater Milk Feeder | 水生小动物直饮器 | 63111 | 59995 |
| `best` | `UnderwaterMilkingStation` | Underwater Milking Station | 水生挤奶站 | 1636 | 1888 |
| `same` | `UnderwaterRanchStation` | Underwater Ranch Station | 水生梳理站 | 2684 | 1890 |
| `create` | `UnderwaterShearingStation` | Underwater Shearing Station | 水生修剪站 | 2501 | 1893 |
| `drill` | `UnderwaterVentDrill` | Marine Drill | 海洋钻机 | 47075 | 31646 |
| `centrif` | `UraniumCentrifuge` | Uranium Centrifuge | 铀素离心机 | 101185 | 74182 |
| `tunnel` | `VerticalWindTunnel` | Vertical Wind Tunnel | 垂直风洞 | 45211 | 26711 |
| `toile` | `WallToilet` | Wall Toilet | 墙排马桶 | 44357 | 49775 |
| `warp` | `WarpConduitReceiver` | Warp Conduit Receiver | 供给传送器输出端 | 105282 | 47420 |
| `send` | `WarpConduitSender` | Warp Conduit Sender | 供给传送器输入端 | 4952 | 3708 |
| `basin` | `WashBasin` | Wash Basin | 洗手盆 | 82031 | 58309 |
| `wash` | `WashSink` | Wash Sink | 洗手池 | 21846 | 11623 |
| `cooler` | `WaterCooler` | Water Cooler | 饮水机 | 51050 | 36921 |
| `made` | `WaterPurifier` | Water Purifier | 净水器 | 2452 | 1903 |
| `group` | `WaterTrap` | Fish Trap | 捕鱼陷阱 | 3566 | 1912 |
| `wide` | `WideFarmTile` | Wide Farm Tile | 宽液培砖 | 8174 | 7029 |
| `wire` | `Wire` | Wire | 电线 | 11394 | 9244 |
| `world` | `WireBridge` | Wire Bridge | 电线桥 | 2375 | 1917 |
| `process` | `WireBridgeHighWattage` | Wire Bridge High Wattage | 高负荷电线接合板 | 2273 | 1920 |
| `main` | `WireRefined` | Wire Refined | 导线 | 2758 | 1925 |
| `color` | `WireRefinedHighWattage` | Wire Refined High Wattage | 高负荷导线 | 3089 | 1933 |
| `report` | `WireRubber` | Wire Rubber | 绝缘导线 | 3019 | 1934 |
| `wooden` | `WoodenDoor` | Wooden Door | 柳条门 | 31251 | 23162 |
| `take` | `WoodGasGenerator` | Wood Gas Generator | 木材燃烧器 | 2304 | 1935 |
| `woods` | `WoodSculpture` | Wood Sculpture | 木雕塑块 | 49324 | 33633 |
| `comple` | `WoodStorage` | Wood Storage | 柴堆 | 2149 | 1946 |
| `free` | `WoodTile` | Wood Tile | 木砖 | 2240 | 1949 |

## Critter (74)

| Token | Canonical ID | Wiki English Name | 中文名 | o200k ID | cl100k ID |
| --- | --- | --- | --- | ---: | ---: |
| `cra` | `CRAB_WOOD` | Oakshell | — | 17094 | 46141 |
| `fres` | `CRAB_FRESH_WATER` | Sanishell | — | 37170 | 49973 |
| `crab` | `CRAB` | Pokeshell | — | 92239 | 60512 |
| `dart` | `CHAMELEON` | Dartle | — | 105964 | 57067 |
| `mosquito` | `MOSQUITO` | Gnit | — | 76572 | 50646 |
| `bee` | `BEE` | Beeta | — | 54283 | 38328 |
| `action` | `CHLORINEGEYSER` | Chlorine Geyser | — | 3736 | 1957 |
| `tropical` | `PACU_TROPICAL` | Tropical Pacu | — | 40068 | 35148 |
| `gulp` | `PACU_CLEANER` | Gulp Fish | — | 61925 | 30879 |
| `index` | `PACU` | Pacu | — | 3472 | 1963 |
| `real` | `PARROTFISH` | Beakon | — | 1374 | 1972 |
| `build` | `SEAHORSE` | Seaquine | — | 3024 | 1977 |
| `blow` | `PUFFERFISH` | Blowter | — | 23420 | 12523 |
| `message` | `SNAIL_IRON` | Gildgo | — | 3176 | 1984 |
| `between` | `SNAIL` | Slogo | — | 2870 | 1990 |
| `head` | `GLOM` | Morb | — | 3189 | 2010 |
| `hatch` | `HATCH_HARD` | Stone Hatch | — | 83315 | 44355 |
| `sage` | `HATCH_VEGGIE` | Sage Hatch | — | 62455 | 39361 |
| `smooth` | `HATCH_METAL` | Smooth Hatch | — | 13241 | 11113 |
| `must` | `HATCH` | Hatch | — | 2804 | 2011 |
| `slug` | `STATERPILLAR_GAS` | Smog Slug | — | 48345 | 25478 |
| `sponge` | `STATERPILLAR_LIQUID` | Sponge Slug | — | 105272 | 69448 |
| `plug` | `STATERPILLAR` | Plug Slug | — | 23830 | 20206 |
| `sweet` | `DIVERGENT_BEETLE` | Sweetle | — | 12418 | 10437 |
| `worm` | `DIVERGENT_WORM` | Grubgrub | — | 40598 | 35311 |
| `glossy` | `DRECKO_PLASTIC` | Glossy Drecko | — | 101904 | 74156 |
| `order` | `DRECKO` | Drecko | — | 2569 | 2015 |
| `contin` | `WOODDEER` | Flox | — | 2590 | 2018 |
| `double` | `GLASSDEER` | Shatter Flox | — | 3503 | 2033 |
| `place` | `ICEBELLY_GOLD` | Regal Bammoth | — | 2475 | 2035 |
| `oper` | `ICEBELLY` | Bammoth | — | 2650 | 2040 |
| `week` | `SEAL` | Spigot Seal | — | 2384 | 2046 |
| `pip` | `SQUIRREL_HUG` | Cuddle Pip | — | 30920 | 24547 |
| `aquatic` | `SQUIRREL_AQUATIC` | Merpip | — | 112890 | 72491 |
| `squirrel` | `SQUIRREL` | Pip | — | 161857 | 91624 |
| `slick` | `OILFLOATER_HIGHTEMP` | Molten Slickster | — | 84577 | 50738 |
| `decor` | `OILFLOATER_DECOR` | Longhair Slickster | — | 10642 | 10799 |
| `slic` | `OILFLOATER` | Slickster | — | 35409 | 22388 |
| `prince` | `PUFT_ALPHA` | Puft Prince | — | 66005 | 42826 |
| `dense` | `PUFT_OXYLITE` | Dense Puft | — | 47446 | 29050 |
| `sque` | `PUFT_BLEACHSTONE` | Squeaky Puft | — | 53600 | 32232 |
| `program` | `PUFT` | Puft | — | 2193 | 2068 |
| `moo` | `MOO` | Gassy Moo | — | 22098 | 46971 |
| `diesel` | `DIESELMOO` | Husky Moo | — | 39971 | 33880 |
| `mol` | `MOLE_DELICACY` | Delecta Vole | — | 9192 | 22337 |
| `shove` | `MOLE` | Shove Vole | — | 179534 | 85715 |
| `shock` | `SHOCKWORM` | Shockworm | — | 19304 | 10988 |
| `bug` | `LIGHTBUG_ORANGE` | Sun Bug | — | 19154 | 10077 |
| `royal` | `LIGHTBUG_PURPLE` | Royal Bug | — | 31994 | 30336 |
| `pink` | `LIGHTBUG_PINK` | Coral Bug | — | 22350 | 18718 |
| `azure` | `LIGHTBUG_BLUE` | Azure Bug | — | 125421 | 77630 |
| `black` | `LIGHTBUG_BLACK` | Abyss Bug | — | 5960 | 3776 |
| `crystal` | `LIGHTBUG_CRYSTAL` | Radiant Bug | — | 36111 | 26110 |
| `radioactive` | `LIGHTBUG_RADIOACTIVE` | Ionizing Bug | — | 103093 | 59862 |
| `shine` | `LIGHTBUG` | Shine Bug | — | 37606 | 33505 |
| `response` | `RAPTOR` | Rhex | — | 3322 | 2077 |
| `struct` | `PREHISTORICPACU` | Jawbo | — | 3539 | 2080 |
| `code` | `STEGO` | Lumb | — | 3490 | 2082 |
| `without` | `ALGAE_STEGO` | Blum Lumb | — | 2935 | 2085 |
| `butterfly` | `BUTTERFLY` | Mimika | — | 86416 | 56269 |
| `still` | `SEAFAIRY` | Kelpole | — | 2928 | 2103 |
| `seat` | `SEATURTLE` | Orehull | — | 15512 | 10954 |
| `glo` | `SQUID` | Glo Squid | — | 91107 | 14015 |
| `provid` | `GEYSER` | Steam Geyser | — | 2281 | 2104 |
| `assert` | `METHANEGEYSER` | Natural Gas Geyser | — | 3696 | 2105 |
| `well` | `OIL_WELL` | Oil Reservoir | — | 1775 | 1664 |
| `field` | `STEAMSPOUT` | Steam Spout | — | 3259 | 2115 |
| `cour` | `PROPANESPOUT` | Propane Spout | — | 2871 | 2126 |
| `oils` | `OILSPOUT` | Oil Spout | — | 37022 | 32462 |
| `team` | `PACUEGG` | Pacu Egg | — | 3214 | 2128 |
| `mysterious` | `MYSTERYEGG` | Mysterious Egg | — | 44124 | 26454 |
| `quartz` | `PINKROCK` | Lumen Quartz | — | 68075 | 52255 |
| `carved` | `PINKROCKCARVED` | Carved Lumen Quartz | — | 79953 | 49267 |
| `both` | `SEAURCHIN` | Pinpoki | — | 2973 | 2225 |

## Plant (65)

| Token | Canonical ID | Wiki English Name | 中文名 | o200k ID | cl100k ID |
| --- | --- | --- | --- | ---: | ---: |
| `vine` | `GREEDYGREEN` | Avari Vine | — | 33801 | 30050 |
| `ferv` | `HEATBULB` | Fervine | — | 95266 | 67475 |
| `bulb` | `HEATBULBSEED` | Fervine Bulb | — | 69174 | 46912 |
| `dusk` | `MUSHROOMPLANT` | Dusk Cap | — | 161827 | 93985 |
| `swamp` | `SWAMPLILY` | Balm Lily | — | 156318 | 67172 |
| `tree` | `JUNGLEGASPLANT` | Palmera Tree | — | 8165 | 5021 |
| `second` | `URCHINPLANT` | Pinpoket | — | 3099 | 2132 |
| `blossom` | `PRICKLEFLOWER` | Bristle Blossom | — | 128113 | 89858 |
| `wheat` | `COLDWHEAT` | Sleet Wheat | — | 51109 | 34153 |
| `grass` | `GASGRASS` | Gas Grass | — | 22832 | 16763 |
| `bluff` | `PRICKLEGRASS` | Bluff Briar | — | 151360 | 97388 |
| `burst` | `CYLINDRICA` | Bliss Burst | — | 37214 | 21165 |
| `going` | `BULBLOOM` | Bulbloom | — | 2966 | 2133 |
| `toes` | `TOEPLANT` | Tranquil Toes | — | 59707 | 45713 |
| `mell` | `WINECUPS` | Mellow Mallow | — | 31939 | 54448 |
| `spor` | `EVILFLOWER` | Sporechid | — | 55133 | 62016 |
| `leaf` | `LEAFYPLANT` | Mirth Leaf | — | 25882 | 16312 |
| `jumping` | `CACTUSPLANT` | Jumping Joya | — | 50586 | 30102 |
| `bud` | `BULBPLANT` | Buddy Bud | — | 6538 | 37808 |
| `fact` | `ICEFLOWER` | Idylla Flower | — | 2840 | 2144 |
| `android` | `WATERCUPS` | Husha Cups | — | 2925 | 2151 |
| `bush` | `HARDSKINBERRYPLANT` | Pikeapple Bush | — | 45013 | 30773 |
| `squash` | `CARROTPLANT` | Plume Squash Plant | — | 86357 | 59576 |
| `writ` | `SPACETREE` | Bonbon Tree | — | 2738 | 2155 |
| `vera` | `BLUE_GRASS` | Alveo Vera | — | 36679 | 92344 |
| `meal` | `BASICSINGLEHARVESTPLANT` | Mealwood | — | 17736 | 15496 |
| `dew` | `DEWDRIPPERPLANT` | Dew Dripper | — | 100000 | 67532 |
| `bucket` | `SWAMPHARVESTPLANT` | Bog Bucket | — | 28257 | 15994 |
| `spin` | `WORMPLANT` | Spindly Grubfruit Plant | — | 17464 | 12903 |
| `grub` | `SUPERWORMPLANT` | Grubfruit Plant | — | 121374 | 74806 |
| `salty` | `SALTYSTICKSPLANT` | Sodicane | — | 120991 | 74975 |
| `home` | `BASICFABRICMATERIALPLANT` | Thimble Reed | — | 2237 | 2162 |
| `buried` | `BASICFORAGEPLANTPLANTED` | Buried Muckroot | — | 50232 | 28016 |
| `sher` | `ICECAVESFORAGEPLANTPLANTED` | Sherberry Plant | — | 76599 | 35313 |
| `forest` | `FORESTFORAGEPLANTPLANTED` | Hexalent | — | 19458 | 13952 |
| `left` | `SWAMPFORAGEPLANTPLANTED` | Swamp Chard | — | 3561 | 2163 |
| `cold` | `COLDBREATHER` | Wheezewort | — | 12146 | 9439 |
| `direct` | `DINOFERN` | Megafrond | — | 2823 | 2167 |
| `exper` | `OXYCORAL` | Flue Coral | — | 1794 | 2183 |
| `star` | `PLANKTONCORAL` | Starnacle | — | 8253 | 6917 |
| `clam` | `CLAM` | Clampum | — | 117506 | 60610 |
| `allow` | `TUBEWORM` | Tublia | — | 3763 | 2187 |
| `page` | `MUSSELSPROUT` | Mussel Sprout | — | 3011 | 2199 |
| `palm` | `DEWPALM` | Gum Palm | — | 44711 | 33552 |
| `fila` | `FILAMENTPLANT` | Petta Pouf | — | 71116 | 49869 |
| `around` | `FLYTRAPPLANT` | Lura Plant | — | 2846 | 2212 |
| `rece` | `KELPPLANT` | Seakomb | — | 2707 | 2215 |
| `pinch` | `SPICE_VINE` | Pincha Pepperplant | — | 75261 | 50346 |
| `dash` | `SALTPLANT` | Dasha Saltvine | — | 38874 | 24858 |
| `really` | `FILTERPLANT` | Hydrocactus | — | 2715 | 2216 |
| `node` | `VINEMOTHER` | Ovagro Node | — | 4596 | 2494 |
| `image` | `VINEBRANCH` | Ovagro Vine | — | 3621 | 2217 |
| `tower` | `SEATREE` | Tower Kelp | — | 35225 | 21970 |
| `target` | `SEATREEBRANCH` | Tower Kelp | — | 3783 | 2218 |
| `level` | `OXYFERN` | Oxyfern | — | 3211 | 2237 |
| `config` | `BEAN_PLANT` | Nosh Sprout | — | 3833 | 2242 |
| `woo` | `WOOD_TREE` | Arbor Tree | — | 114885 | 69732 |
| `branch` | `WOOD_TREE_BRANCH` | Arbor Tree Branch | — | 14338 | 9046 |
| `document` | `SEALETTUCE` | Waterweed | — | 3213 | 2246 |
| `satur` | `CRITTERTRAPPLANT` | Saturn Critter Trap | — | 41720 | 94577 |
| `experiment` | `SAPTREE` | Experiment 52B | — | 12527 | 9526 |
| `stalk` | `GARDENFOODPLANT` | Sweatcorn Stalk | — | 68054 | 55972 |
| `gard` | `GARDENFORAGEPLANTPLANTED` | Snactus | — | 18283 | 22641 |
| `butter` | `BUTTERFLYPLANT` | Mimika Bud | — | 18911 | 14432 |
| `ring` | `GARDENDECORPLANT` | Ring Rosebush | — | 12796 | 10264 |

## Medicine (9)

| Token | Canonical ID | Wiki English Name | 中文名 | o200k ID | cl100k ID |
| --- | --- | --- | --- | ---: | ---: |
| `placebo` | `PLACEBO` | Placebo | — | 84164 | 43715 |
| `vitamin` | `BASICBOOSTER` | Vitamin Chews | — | 30193 | 28170 |
| `immun` | `INTERMEDIATEBOOSTER` | Immuno Booster | — | 28152 | 33119 |
| `medication` | `ANTIHISTAMINE` | Allergy Medication | — | 26547 | 24099 |
| `tablet` | `BASICCURE` | Curative Tablet | — | 21414 | 21354 |
| `pack` | `INTERMEDIATECURE` | Medical Pack | — | 5356 | 3854 |
| `serum` | `ADVANCEDCURE` | Serum Vial | — | 58288 | 41529 |
| `pill` | `BASICRADPILL` | Basic Rad Pill | — | 14466 | 15530 |
| `intermediate` | `INTERMEDIATERADPILL` | Intermediate Rad Pill | — | 47388 | 29539 |

## Industrial (41)

| Token | Canonical ID | Wiki English Name | 中文名 | o200k ID | cl100k ID |
| --- | --- | --- | --- | ---: | ---: |
| `gear` | `LUBRICATIONSTICK` | Gear Balm | — | 16805 | 14787 |
| `local` | `TALLOWLUBRICATIONSTICK` | Tallow Gear Balm | — | 2698 | 2254 |
| `bank` | `ELECTROBANK_URANIUM_ORE` | Uranium Ore Power Bank | — | 6922 | 6201 |
| `elect` | `ELECTROBANK_METAL_ORE` | Metal Power Bank | — | 4471 | 4135 |
| `atomic` | `ELECTROBANK_SELFCHARGING` | Atomic Power Bank | — | 50468 | 25524 |
| `eco` | `ELECTROBANK` | Eco Power Bank | — | 40080 | 42688 |
| `conf` | `ELECTROBANK_EMPTY` | Empty Eco Power Bank | — | 2815 | 2389 |
| `scrap` | `ELECTROBANK_GARBAGE` | Power Bank Scrap | — | 51504 | 21512 |
| `fue` | `FUEL_BRICK` | Fuel Brick | — | 10684 | 22800 |
| `during` | `BASIC_FABRIC` | Reed Fiber | — | 3354 | 2391 |
| `console` | `PLANT_FIBER` | Plant Husk | — | 3887 | 2393 |
| `product` | `PLANKTON_CORAL_PRODUCT` | Phosphorite | — | 1888 | 2027 |
| `feather` | `FEATHER_FABRIC` | Feather Fiber | — | 87182 | 50876 |
| `against` | `DEWDRIP` | Dewdrip | — | 4372 | 2403 |
| `components` | `TRAP_PARTS` | Trap Components | — | 10674 | 6956 |
| `tools` | `POWER_STATION_TOOLS` | Microchip | — | 8437 | 7526 |
| `far` | `FARM_STATION_TOOLS` | Micronutrient Fertilizer | — | 4150 | 3117 |
| `width` | `PLASTIC_GASKET` | Plastic Gasket | — | 4345 | 2430 |
| `label` | `RUBBER_GASKET` | Rubber Gasket | — | 4208 | 2440 |
| `parts` | `MACHINE_PARTS` | Custom Parts | — | 7881 | 5596 |
| `datab` | `RESEARCH_DATABANK` | Data Bank | — | 145033 | 72340 |
| `project` | `ORBITAL_RESEARCH_DATABANK` | Data Bank | — | 2993 | 2447 |
| `eg` | `EGG_SHELL` | Egg Shell | — | 9768 | 8866 |
| `crest` | `GOLD_BELLY_CROWN` | Regal Bammoth Crest | — | 121682 | 73024 |
| `poke` | `CRAB_SHELL` | Pokeshell Molt | — | 102821 | 52651 |
| `bab` | `BABY_CRAB_SHELL` | Small Pokeshell Molt | — | 6706 | 16993 |
| `slog` | `SNAIL_SHELL` | Slogo Molt | — | 96742 | 36049 |
| `element` | `SNAIL_IRON_SHELL` | Gildgo Molt | — | 3577 | 2449 |
| `success` | `WOOD` | Wood | — | 3505 | 2450 |
| `recharge` | `GENE_SHUFFLER_RECHARGE` | Vacillator Recharge | — | 61780 | 47923 |
| `tables` | `TABLE_SALT` | Table Salt | — | 16584 | 12920 |
| `date` | `REFINED_SUGAR` | Refined Sugar | — | 3521 | 2457 |
| `match` | `URCHIN` | Pinpoki | — | 3981 | 2489 |
| `poop` | `ICE_BELLY_POOP` | Bammoth Patty | — | 141555 | 76916 |
| `package` | `CARGO_CAPSULE` | Care Package | — | 9726 | 6462 |
| `payload` | `RAILGUNPAYLOAD` | Interplanetary Payload | — | 14618 | 7885 |
| `blasts` | `MISSILE_BASIC` | Blastshot | — | 192774 | 75141 |
| `intra` | `MISSILE_LONGRANGE_VANILLADLC4` | Intracosmic Blastshot | — | 66609 | 50938 |
| `intr` | `MISSILE_LONGRANGE` | Intracosmic Blastshot | — | 12676 | 10805 |
| `debris` | `DEBRISPAYLOAD` | Rocket Debris | — | 41941 | 35098 |
| `journal` | `DREAMJOURNAL` | Dream Journal | — | 12290 | 8486 |

## Booster (19)

| Token | Canonical ID | Wiki English Name | 中文名 | o200k ID | cl100k ID |
| --- | --- | --- | --- | ---: | ---: |
| `digging` | `BOOSTER_DIG1` | Digging Booster | — | 73637 | 42200 |
| `extreme` | `BOOSTER_DIG2` | Extreme Digging Booster | — | 23700 | 14560 |
| `construction` | `BOOSTER_CONSTRUCT1` | Construction Booster | — | 9770 | 8246 |
| `crop` | `BOOSTER_FARM1` | Crop Tending Booster | — | 31158 | 19641 |
| `boost` | `BOOSTER_RANCH1` | Ranching Booster | — | 12110 | 7916 |
| `content` | `BOOSTER_COOK1` | Grilling Booster | — | 3100 | 2262 |
| `art` | `BOOSTER_ART1` | Masterworks Art Booster | — | 1957 | 1989 |
| `researching` | `BOOSTER_RESEARCH1` | Researching Booster | — | 56809 | 45243 |
| `astronomy` | `BOOSTER_RESEARCH2` | Astronomy Booster | — | 145390 | 82213 |
| `applied` | `BOOSTER_RESEARCH3` | Applied Sciences Booster | — | 13335 | 9435 |
| `quest` | `BOOSTER_PILOT1` | Piloting Booster | — | 2606 | 2271 |
| `float` | `BOOSTER_PILOTVANILLA1` | Rocketry Booster | — | 4428 | 2273 |
| `training` | `BOOSTER_SUITS1` | Suit Training Booster | — | 6151 | 4967 |
| `strength` | `BOOSTER_CARRY1` | Strength Booster | — | 9386 | 8333 |
| `engineering` | `BOOSTER_OP1` | Engineering Booster | — | 16411 | 15009 |
| `advance` | `BOOSTER_OP2` | Advanced Construction Booster | — | 14805 | 12178 |
| `medical` | `BOOSTER_MEDICINE1` | Advanced Medical Booster | — | 7774 | 6593 |
| `tid` | `BOOSTER_TIDY1` | Tidying Booster | — | 8692 | 13413 |
| `swim` | `BOOSTER_MOD_SWIM` | Swim Hack Booster | — | 39772 | 16587 |

## Food (84)

| Token | Canonical ID | Wiki English Name | 中文名 | o200k ID | cl100k ID |
| --- | --- | --- | --- | ---: | ---: |
| `foods` | `FOODSPLAT` | Food Splatter | — | 18747 | 15657 |
| `burger` | `BURGER` | Frost Burger | — | 56126 | 45723 |
| `nutrient` | `FIELDRATION` | Nutrient Bar | — | 72324 | 50123 |
| `mush` | `MUSHBAR` | Mush Bar | — | 38218 | 30823 |
| `wrap` | `MUSHROOMWRAP` | Mushroom Wrap | — | 20404 | 15411 |
| `lett` | `MICROWAVEDLETTUCE` | Microwaved Lettuce | — | 17343 | 51681 |
| `gamma` | `GAMMAMUSH` | Gamma Mush | — | 40570 | 22350 |
| `berry` | `FRUITCAKE` | Berry Sludge | — | 119910 | 86188 |
| `popcorn` | `POPCORN` | Popcorn | — | 95791 | 70805 |
| `sushi` | `SUSHI` | Sushi | — | 85535 | 67322 |
| `develop` | `LETTUCE` | Lettuce | — | 2575 | 2274 |
| `pasta` | `PASTA` | Pasta | — | 33847 | 37547 |
| `pancakes` | `PANCAKES` | Soufflé Pancakes | — | 107762 | 80960 |
| `fille` | `PREHISTORICPACUFILLET` | Jawbo Fillet | — | 42819 | 37254 |
| `fill` | `FISHMEAT` | Fish Fillet | — | 6954 | 5266 |
| `treat` | `FISHFOOD` | Pacu Treat | — | 4665 | 4322 |
| `meat` | `MEAT` | Meat | — | 20872 | 13339 |
| `tough` | `DINOSAURMEAT` | Tough Meat | — | 15500 | 11292 |
| `tender` | `SMOKEDDINOSAURMEAT` | Tender Brisket | — | 33584 | 28682 |
| `smoked` | `SMOKEDFISH` | Smoked Fish | — | 90033 | 48637 |
| `smoke` | `SMOKEDVEGETABLES` | Veggie Poppers | — | 27122 | 16603 |
| `plan` | `PLANTMEAT` | Plant Meat | — | 3496 | 3197 |
| `raw` | `SHELLFISHMEAT` | Raw Shellfish | — | 11428 | 7257 |
| `mushroom` | `MUSHROOM` | Mushroom | — | 97568 | 58466 |
| `seafood` | `COOKEDFISH` | Cooked Seafood | — | 65993 | 53405 |
| `cooked` | `COOKEDMEAT` | Barbeque | — | 37881 | 30205 |
| `fries` | `FRIESCARROT` | Squash Fries | — | 91469 | 53031 |
| `taco` | `DEEPFRIEDFISH` | Fish Taco | — | 147782 | 91941 |
| `shell` | `DEEPFRIEDSHELLFISH` | Shellfish Tempura | — | 20059 | 12811 |
| `steak` | `DEEPFRIEDMEAT` | Deep Fried Steak | — | 67314 | 50059 |
| `poss` | `DEEPFRIEDNOSH` | Nosh Noms | — | 2456 | 2278 |
| `pickle` | `PICKLEDMEAL` | Pickled Meal | — | 50215 | 22975 |
| `fry` | `FRIEDMUSHBAR` | Mush Fry | — | 46460 | 53646 |
| `extends` | `RAWEGG` | Raw Egg | — | 3658 | 2289 |
| `cook` | `COOKEDEGG` | Omelette | — | 4947 | 4394 |
| `fried` | `FRIEDMUSHROOM` | Fried Mushroom | — | 57042 | 41951 |
| `skew` | `COOKEDPIKEAPPLE` | Pikeapple Skewer | — | 88378 | 41643 |
| `prick` | `PRICKLEFRUIT` | Bristle Berry | — | 158232 | 89800 |
| `gris` | `GRILLEDPRICKLEFRUIT` | Gristle Berry | — | 75500 | 86930 |
| `bog` | `SWAMPFRUIT` | Bog Jelly | — | 29351 | 35519 |
| `delights` | `SWAMPDELIGHTS` | Swampy Delights | — | 129372 | 96775 |
| `fore` | `WORMBASICFRUIT` | Spindly Grubfruit | — | 3728 | 2291 |
| `nut` | `WORMBASICFOOD` | Roast Grubfruit Nut | — | 9030 | 10184 |
| `worms` | `WORMSUPERFRUIT` | Grubfruit | — | 109127 | 63000 |
| `preserve` | `WORMSUPERFOOD` | Grubfruit Preserve | — | 33507 | 21813 |
| `pie` | `BERRYPIE` | Mixed Berry Pie | — | 5148 | 4447 |
| `bun` | `COLDWHEATBREAD` | Frost Bun | — | 24100 | 45921 |
| `bean` | `BEAN` | Nosh Bean | — | 27771 | 21059 |
| `pepper` | `SPICENUT` | Pincha Peppernut | — | 31789 | 25349 |
| `fig` | `VINEFRUIT` | Ovagro Fig | — | 5840 | 4237 |
| `uni` | `URCHINMEAT` | Uni | — | 49783 | 48986 |
| `bread` | `SPICEBREAD` | Pepper Bread | — | 19544 | 16385 |
| `turf` | `SURFANDTURF` | Surf'n'Turf | — | 84179 | 60090 |
| `tofu` | `TOFU` | Tofu | — | 122750 | 80247 |
| `spicy` | `SPICYTOFU` | Spicy Tofu | — | 68338 | 48351 |
| `beans` | `CURRY` | Curried Beans | — | 36225 | 27994 |
| `stuffed` | `SALSA` | Stuffed Berry | — | 70069 | 45413 |
| `great` | `HARDSKINBERRY` | Pikeapple | — | 2212 | 2294 |
| `carrot` | `CARROT` | Plume Squash | — | 121234 | 75294 |
| `grain` | `FERNFOOD` | Megafrond Grain | — | 35285 | 24875 |
| `month` | `PEMMICAN` | Pemmican | — | 2944 | 2305 |
| `happ` | `BASICPLANTFOOD` | Meal Lice | — | 3034 | 2306 |
| `title` | `BASICPLANTBAR` | Liceloaf | — | 3809 | 2316 |
| `context` | `BASICFORAGEPLANT` | Muckroot | — | 3814 | 2317 |
| `fruit` | `FORESTFORAGEPLANT` | Hexalent Fruit | — | 15310 | 14098 |
| `heart` | `SWAMPFORAGEPLANT` | Swamp Chard Heart | — | 5604 | 4851 |
| `life` | `ICECAVESFORAGEPLANT` | Sherberry | — | 2615 | 2324 |
| `tongue` | `AQUATICFORAGEPLANT` | Mussel Tongue | — | 42668 | 25466 |
| `pile` | `ROTPILE` | Rot Pile | — | 39732 | 27402 |
| `slee` | `COLDWHEATSEED` | Sleet Wheat Grain | — | 23983 | 22399 |
| `incre` | `BEANPLANTSEED` | Nosh Bean | — | 3032 | 2333 |
| `catch` | `QUICHE` | Mushroom Quiche | — | 3494 | 2339 |
| `sweat` | `GARDENFOODPLANTFOOD` | Sweatcorn | — | 42458 | 28566 |
| `coun` | `GARDENFORAGEPLANT` | Snac Fruit | — | 2692 | 2346 |
| `sticks` | `SALTYSTICKSFOOD` | Salty Sticks | — | 54819 | 34240 |
| `butt` | `BUTTERFLYPLANTSEED` | Mimillet | — | 49937 | 31056 |
| `toasted` | `BUTTERFLYFOOD` | Toasted Mimillet | — | 146316 | 93972 |
| `change` | `EDAMAME` | Edamame | — | 3343 | 2349 |
| `roll` | `MAKI` | Sushi Roll | — | 8465 | 6638 |
| `position` | `NIGIRI` | Nigiri | — | 4010 | 2361 |
| `calam` | `SQUIDMEAT` | Calamari | — | 117183 | 80933 |
| `book` | `NORI` | Nori | — | 2392 | 2363 |
| `gover` | `CAVIAR` | Caviar | — | 3996 | 2372 |
| `tong` | `MUSSELTONGUE` | Mussel Tongue | — | 32855 | 22076 |

## Ingredient (3)

| Token | Canonical ID | Wiki English Name | 中文名 | o200k ID | cl100k ID |
| --- | --- | --- | --- | ---: | ---: |
| `version` | `SWAMPLILYFLOWER` | Balm Lily Flower | — | 3926 | 2373 |
| `root` | `GINGER` | Tonic Root | — | 6577 | 3789 |
| `base` | `KELP` | Seakomb Leaf | — | 3611 | 2385 |

## Spice (4)

| Token | Canonical ID | Wiki English Name | 中文名 | o200k ID | cl100k ID |
| --- | --- | --- | --- | ---: | ---: |
| `spice` | `MACHINERY_SPICE` | Machinist Spice | — | 60207 | 42786 |
| `another` | `PILOTING_SPICE` | Rocketeer Spice | — | 3613 | 2500 |
| `fresh` | `PRESERVING_SPICE` | Freshener Spice | — | 8982 | 7878 |
| `stre` | `STRENGTH_SPICE` | Brawny Spice | — | 17635 | 5527 |

## Equipment (31)

| Token | Canonical ID | Wiki English Name | 中文名 | o200k ID | cl100k ID |
| --- | --- | --- | --- | ---: | ---: |
| `care` | `OXYGEN_MASK` | Oxygen Mask | — | 2631 | 2512 |
| `atm` | `ATMO_SUIT` | Atmo Suit | — | 83327 | 70887 |
| `helmet` | `ATMO_SUIT_HELMET` | Default Atmo Helmet | — | 61796 | 32635 |
| `uniform` | `ATMO_SUIT_BODY` | Default Atmo Uniform | — | 21219 | 14113 |
| `gloves` | `ATMO_SUIT_GLOVES` | Default Atmo Gloves | — | 53855 | 36516 |
| `belt` | `ATMO_SUIT_BELT` | Default Atmo Belt | — | 28328 | 19671 |
| `boots` | `ATMO_SUIT_SHOES` | Default Atmo Boots | — | 36056 | 26302 |
| `default` | `JET_SUIT_SHOES` | Default Jet Boots | — | 2787 | 1670 |
| `je` | `JET_SUIT_HELMET` | Default Jet Helmet | — | 1264 | 4864 |
| `body` | `JET_SUIT_BODY` | Default Jet Uniform | — | 3641 | 2547 |
| `sui` | `JET_SUIT_GLOVES` | Default Jet Gloves | — | 64026 | 84753 |
| `aqu` | `AQUA_SUIT` | Aqua Suit | — | 6926 | 15715 |
| `therm` | `TEMPERATURE_SUIT` | Thermo Suit | — | 17576 | 30945 |
| `jets` | `JET_SUIT` | Jet Suit | — | 83682 | 44305 |
| `effect` | `LEAD_SUIT` | Lead Suit | — | 3159 | 2515 |
| `service` | `RUBBERBOOTS` | Rubber Boots | — | 2570 | 2532 |
| `vest` | `COOL_VEST` | Cool Vest | — | 18874 | 28705 |
| `coat` | `WARM_VEST` | Warm Coat | — | 34029 | 23724 |
| `funk` | `FUNKY_VEST` | Snazzy Suit | — | 20263 | 69392 |
| `since` | `DRYSUIT` | Swimwear | — | 3630 | 2533 |
| `primo` | `CUSTOMCLOTHING` | Primo Garb | — | 54449 | 62332 |
| `glove` | `CLOTHING_GLOVES` | Default Gloves | — | 92902 | 56520 |
| `tops` | `CLOTHING_TOPS` | Default Top | — | 40755 | 33522 |
| `bottoms` | `CLOTHING_BOTTOMS` | Default Bottom | — | 145726 | 93650 |
| `footwear` | `CLOTHING_SHOES` | Default Footwear | — | 82573 | 68172 |
| `hats` | `CLOTHING_HATS` | Default Headgear | — | 62632 | 45526 |
| `accessory` | `CLOTHING_ACCESORIES` | Default Accessory | — | 58279 | 43081 |
| `full` | `OXYGEN_TANK` | Oxygen Tank | — | 3149 | 2539 |
| `tan` | `OXYGEN_TANK_UNDERWATER` | Oxygen Rebreather | — | 8323 | 14531 |
| `friend` | `EQUIPPABLEBALLOON` | Balloon Friend | — | 5168 | 4333 |
| `sleep` | `SLEEPCLINICPAJAMAS` | Pajamas | — | 8746 | 6212 |
