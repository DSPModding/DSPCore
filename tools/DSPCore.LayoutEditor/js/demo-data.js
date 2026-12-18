/* DSPCore Layout Editor — Built-in Realistic DSP Demo Snapshot Dataset */
(function (root) {
  'use strict';

  var NS = root.DSPLayoutEditor = root.DSPLayoutEditor || {};

  function buildDemoSnapshot(withConflicts) {
    var tabs = [
      { slot: 1, id: 'vanilla:items', title: '物品', ownerModGuid: 'vanilla' },
      { slot: 2, id: 'vanilla:buildings', title: '建筑', ownerModGuid: 'vanilla' },
      { slot: 3, id: 'com.example.quantum:quantum', title: '量子工业', ownerModGuid: 'com.example.quantum' }
    ];

    var items = [
      // Vanilla Raw & Smelted (Tab 1)
      { id: 1001, name: '铁矿', gridIndex: 1101, type: 1, buildIndex: 0, iconIndex: 1, iconPath: 'Icons/ItemRecipe/iron-ore', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1002, name: '铜矿', gridIndex: 1102, type: 1, buildIndex: 0, iconIndex: 2, iconPath: 'Icons/ItemRecipe/copper-ore', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1003, name: '硅石', gridIndex: 1103, type: 1, buildIndex: 0, iconIndex: 3, iconPath: 'Icons/ItemRecipe/silicium-ore', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1004, name: '钛石', gridIndex: 1104, type: 1, buildIndex: 0, iconIndex: 4, iconPath: 'Icons/ItemRecipe/titanium-ore', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1005, name: '石矿', gridIndex: 1105, type: 1, buildIndex: 0, iconIndex: 5, iconPath: 'Icons/ItemRecipe/stone-ore', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1006, name: '煤矿', gridIndex: 1106, type: 1, buildIndex: 0, iconIndex: 6, iconPath: 'Icons/ItemRecipe/coal-ore', sourceModGuid: 'vanilla', isVanilla: true },

      { id: 1101, name: '铁块', gridIndex: 1201, type: 2, buildIndex: 0, iconIndex: 12, iconPath: 'Icons/ItemRecipe/iron-plate', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1102, name: '磁铁', gridIndex: 1202, type: 2, buildIndex: 0, iconIndex: 13, iconPath: 'Icons/ItemRecipe/magnet', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1103, name: '钢材', gridIndex: 1203, type: 2, buildIndex: 0, iconIndex: 14, iconPath: 'Icons/ItemRecipe/steel-plate', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1104, name: '铜块', gridIndex: 1204, type: 2, buildIndex: 0, iconIndex: 15, iconPath: 'Icons/ItemRecipe/copper-plate', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1105, name: '高纯硅块', gridIndex: 1205, type: 2, buildIndex: 0, iconIndex: 16, iconPath: 'Icons/ItemRecipe/silicium-single-crystal', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1106, name: '钛块', gridIndex: 1206, type: 2, buildIndex: 0, iconIndex: 17, iconPath: 'Icons/ItemRecipe/titanium-plate', sourceModGuid: 'vanilla', isVanilla: true },

      { id: 1201, name: '齿轮', gridIndex: 1301, type: 3, buildIndex: 0, iconIndex: 25, iconPath: 'Icons/ItemRecipe/gear-wheel', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1202, name: '磁线圈', gridIndex: 1302, type: 3, buildIndex: 0, iconIndex: 26, iconPath: 'Icons/ItemRecipe/magnetism-wire', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1203, name: '电动机', gridIndex: 1303, type: 3, buildIndex: 0, iconIndex: 27, iconPath: 'Icons/ItemRecipe/electric-motor', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1204, name: '电磁涡轮', gridIndex: 1304, type: 3, buildIndex: 0, iconIndex: 28, iconPath: 'Icons/ItemRecipe/mag-turbine', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1205, name: '超级磁场环', gridIndex: 1305, type: 3, buildIndex: 0, iconIndex: 29, iconPath: 'Icons/ItemRecipe/hyper-magnetism-ring', sourceModGuid: 'vanilla', isVanilla: true },

      { id: 1301, name: '电路板', gridIndex: 1401, type: 3, buildIndex: 0, iconIndex: 35, iconPath: 'Icons/ItemRecipe/circuit-board', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1302, name: '微晶元件', gridIndex: 1402, type: 3, buildIndex: 0, iconIndex: 36, iconPath: 'Icons/ItemRecipe/micro-component', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1303, name: '处理器', gridIndex: 1403, type: 3, buildIndex: 0, iconIndex: 37, iconPath: 'Icons/ItemRecipe/processor', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1304, name: '位面过滤器', gridIndex: 1404, type: 3, buildIndex: 0, iconIndex: 38, iconPath: 'Icons/ItemRecipe/plane-filter', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1305, name: '量子芯片', gridIndex: 1405, type: 3, buildIndex: 0, iconIndex: 39, iconPath: 'Icons/ItemRecipe/quantum-processor', sourceModGuid: 'vanilla', isVanilla: true },

      { id: 6001, name: '电磁矩阵', gridIndex: 1701, type: 11, buildIndex: 0, iconIndex: 81, iconPath: 'Icons/ItemRecipe/t-matrix', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 6002, name: '能量矩阵', gridIndex: 1702, type: 11, buildIndex: 0, iconIndex: 82, iconPath: 'Icons/ItemRecipe/e-matrix', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 6003, name: '结构矩阵', gridIndex: 1703, type: 11, buildIndex: 0, iconIndex: 83, iconPath: 'Icons/ItemRecipe/c-matrix', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 6004, name: '信息矩阵', gridIndex: 1704, type: 11, buildIndex: 0, iconIndex: 84, iconPath: 'Icons/ItemRecipe/i-matrix', sourceModGuid: 'vanilla', isVanilla: true },

      // Vanilla Buildings (Tab 2)
      { id: 2201, name: '电力感应塔', gridIndex: 2101, type: 6, buildIndex: 101, iconIndex: 101, iconPath: 'Icons/ItemRecipe/tesla-coil', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 2203, name: '风力涡轮机', gridIndex: 2102, type: 6, buildIndex: 102, iconIndex: 102, iconPath: 'Icons/ItemRecipe/wind-turbine', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 2301, name: '采矿机', gridIndex: 2201, type: 6, buildIndex: 201, iconIndex: 110, iconPath: 'Icons/ItemRecipe/mining-drill', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 2302, name: '电弧熔炉', gridIndex: 2202, type: 6, buildIndex: 202, iconIndex: 111, iconPath: 'Icons/ItemRecipe/smelter', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 2303, name: '制造台 Mk.I', gridIndex: 2301, type: 6, buildIndex: 301, iconIndex: 112, iconPath: 'Icons/ItemRecipe/assembler-1', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 2304, name: '制造台 Mk.II', gridIndex: 2302, type: 6, buildIndex: 302, iconIndex: 113, iconPath: 'Icons/ItemRecipe/assembler-2', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 2305, name: '制造台 Mk.III', gridIndex: 2303, type: 6, buildIndex: 303, iconIndex: 114, iconPath: 'Icons/ItemRecipe/assembler-3', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 2901, name: '矩阵研究站', gridIndex: 2401, type: 6, buildIndex: 401, iconIndex: 120, iconPath: 'Icons/ItemRecipe/lab', sourceModGuid: 'vanilla', isVanilla: true },

      // Sample Mod Items (Tab 3 + Unplaced)
      { id: 9101, name: '量子晶圆', gridIndex: 3101, type: 3, buildIndex: 0, iconIndex: 201, iconPath: 'Assets/quantum/wafer', sourceModGuid: 'com.example.quantum', isVanilla: false },
      { id: 9102, name: '相干光子核', gridIndex: 3102, type: 3, buildIndex: 0, iconIndex: 202, iconPath: 'Assets/quantum/photon-core', sourceModGuid: 'com.example.quantum', isVanilla: false },
      { id: 9103, name: '纠缠总线', gridIndex: 3103, type: 3, buildIndex: 0, iconIndex: 203, iconPath: 'Assets/quantum/entangled-bus', sourceModGuid: 'com.example.quantum', isVanilla: false },
      { id: 9104, name: '量子制造台', gridIndex: 3201, type: 6, buildIndex: 306, iconIndex: 204, iconPath: 'Assets/quantum/assembler', sourceModGuid: 'com.example.quantum', isVanilla: false },
      { id: 9105, name: '相位校准仪', gridIndex: 0, type: 3, buildIndex: 0, iconIndex: 205, iconPath: 'Assets/quantum/calibrator', sourceModGuid: 'com.example.quantum', isVanilla: false },
      { id: 9201, name: '轨道配重块', gridIndex: withConflicts ? 3101 : 3301, type: 2, buildIndex: 0, iconIndex: 211, iconPath: 'Assets/orbital/ballast', sourceModGuid: 'com.example.orbital', isVanilla: false },
      { id: 9202, name: '天梯碳缆', gridIndex: 3302, type: 3, buildIndex: 0, iconIndex: 212, iconPath: 'Assets/orbital/cable', sourceModGuid: 'com.example.orbital', isVanilla: false },
      { id: 9203, name: '轨道锚定站', gridIndex: 0, type: 6, buildIndex: 502, iconIndex: 213, iconPath: 'Assets/orbital/anchor', sourceModGuid: 'com.example.orbital', isVanilla: false }
    ];

    var recipes = [
      // Vanilla Recipes (Tab 1)
      { id: 1, name: '铁块', gridIndex: 1101, type: 1, timeSpend: 60, items: [1001], itemCounts: [1], results: [1101], resultCounts: [1], preTechId: 0, iconIndex: 12, iconPath: 'Icons/ItemRecipe/iron-plate', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 2, name: '磁铁', gridIndex: 1102, type: 1, timeSpend: 90, items: [1001], itemCounts: [1], results: [1102], resultCounts: [1], preTechId: 0, iconIndex: 13, iconPath: 'Icons/ItemRecipe/magnet', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 3, name: '铜块', gridIndex: 1103, type: 1, timeSpend: 60, items: [1002], itemCounts: [1], results: [1104], resultCounts: [1], preTechId: 0, iconIndex: 15, iconPath: 'Icons/ItemRecipe/copper-plate', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 63, name: '钢材', gridIndex: 1104, type: 1, timeSpend: 180, items: [1101], itemCounts: [3], results: [1103], resultCounts: [1], preTechId: 1102, iconIndex: 14, iconPath: 'Icons/ItemRecipe/steel-plate', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 59, name: '高纯硅块', gridIndex: 1105, type: 1, timeSpend: 120, items: [1003], itemCounts: [2], results: [1105], resultCounts: [1], preTechId: 1102, iconIndex: 16, iconPath: 'Icons/ItemRecipe/silicium-single-crystal', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 65, name: '钛块', gridIndex: 1106, type: 1, timeSpend: 120, items: [1004], itemCounts: [2], results: [1106], resultCounts: [1], preTechId: 1103, iconIndex: 17, iconPath: 'Icons/ItemRecipe/titanium-plate', sourceModGuid: 'vanilla', isVanilla: true },

      { id: 5, name: '齿轮', gridIndex: 1201, type: 4, timeSpend: 60, items: [1101], itemCounts: [1], results: [1201], resultCounts: [1], preTechId: 1002, iconIndex: 25, iconPath: 'Icons/ItemRecipe/gear-wheel', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 6, name: '磁线圈', gridIndex: 1202, type: 4, timeSpend: 60, items: [1102, 1104], itemCounts: [2, 1], results: [1202], resultCounts: [2], preTechId: 1002, iconIndex: 26, iconPath: 'Icons/ItemRecipe/magnetism-wire', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 97, name: '电动机', gridIndex: 1203, type: 4, timeSpend: 120, items: [1101, 1201, 1202], itemCounts: [2, 1, 1], results: [1203], resultCounts: [1], preTechId: 1201, iconIndex: 27, iconPath: 'Icons/ItemRecipe/electric-motor', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 98, name: '电磁涡轮', gridIndex: 1204, type: 4, timeSpend: 120, items: [1203, 1202], itemCounts: [2, 2], results: [1204], resultCounts: [1], preTechId: 1202, iconIndex: 28, iconPath: 'Icons/ItemRecipe/mag-turbine', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 103, name: '超级磁场环', gridIndex: 1205, type: 4, timeSpend: 180, items: [1204, 1102, 1106], itemCounts: [2, 3, 1], results: [1205], resultCounts: [1], preTechId: 1203, iconIndex: 29, iconPath: 'Icons/ItemRecipe/hyper-magnetism-ring', sourceModGuid: 'vanilla', isVanilla: true },

      { id: 50, name: '电路板', gridIndex: 1301, type: 4, timeSpend: 60, items: [1101, 1104], itemCounts: [2, 1], results: [1301], resultCounts: [2], preTechId: 1002, iconIndex: 35, iconPath: 'Icons/ItemRecipe/circuit-board', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 53, name: '微晶元件', gridIndex: 1302, type: 4, timeSpend: 120, items: [1105, 1104], itemCounts: [2, 1], results: [1302], resultCounts: [1], preTechId: 1301, iconIndex: 36, iconPath: 'Icons/ItemRecipe/micro-component', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 51, name: '处理器', gridIndex: 1303, type: 4, timeSpend: 180, items: [1301, 1302], itemCounts: [2, 2], results: [1303], resultCounts: [1], preTechId: 1301, iconIndex: 37, iconPath: 'Icons/ItemRecipe/processor', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 38, name: '位面过滤器', gridIndex: 1304, type: 4, timeSpend: 720, items: [1106, 1303], itemCounts: [2, 1], results: [1304], resultCounts: [1], preTechId: 1311, iconIndex: 38, iconPath: 'Icons/ItemRecipe/plane-filter', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 52, name: '量子芯片', gridIndex: 1305, type: 4, timeSpend: 360, items: [1303, 1304], itemCounts: [2, 2], results: [1305], resultCounts: [1], preTechId: 1312, iconIndex: 39, iconPath: 'Icons/ItemRecipe/quantum-processor', sourceModGuid: 'vanilla', isVanilla: true },

      { id: 9, name: '电磁矩阵', gridIndex: 1701, type: 15, timeSpend: 180, items: [1202, 1301], itemCounts: [1, 1], results: [6001], resultCounts: [1], preTechId: 1002, iconIndex: 81, iconPath: 'Icons/ItemRecipe/t-matrix', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 18, name: '能量矩阵', gridIndex: 1702, type: 15, timeSpend: 360, items: [1006, 1104], itemCounts: [2, 2], results: [6002], resultCounts: [1], preTechId: 1111, iconIndex: 82, iconPath: 'Icons/ItemRecipe/e-matrix', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 27, name: '结构矩阵', gridIndex: 1703, type: 15, timeSpend: 480, items: [1106, 1105], itemCounts: [2, 2], results: [6003], resultCounts: [1], preTechId: 1121, iconIndex: 83, iconPath: 'Icons/ItemRecipe/c-matrix', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 55, name: '信息矩阵', gridIndex: 1704, type: 15, timeSpend: 600, items: [1303, 1205], itemCounts: [2, 1], results: [6004], resultCounts: [1], preTechId: 1302, iconIndex: 84, iconPath: 'Icons/ItemRecipe/i-matrix', sourceModGuid: 'vanilla', isVanilla: true },

      // Vanilla Building Recipes (Tab 2)
      { id: 8, name: '电力感应塔', gridIndex: 2101, type: 4, timeSpend: 60, items: [1101, 1202], itemCounts: [2, 1], results: [2201], resultCounts: [1], preTechId: 1002, iconIndex: 101, iconPath: 'Icons/ItemRecipe/tesla-coil', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 7, name: '风力涡轮机', gridIndex: 2102, type: 4, timeSpend: 240, items: [1101, 1201, 1202], itemCounts: [6, 1, 3], results: [2203], resultCounts: [1], preTechId: 1002, iconIndex: 102, iconPath: 'Icons/ItemRecipe/wind-turbine', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 48, name: '采矿机', gridIndex: 2201, type: 4, timeSpend: 180, items: [1101, 1301, 1202, 1201], itemCounts: [4, 2, 2, 2], results: [2301], resultCounts: [1], preTechId: 1002, iconIndex: 110, iconPath: 'Icons/ItemRecipe/mining-drill', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 56, name: '电弧熔炉', gridIndex: 2202, type: 4, timeSpend: 180, items: [1101, 1005, 1301, 1202], itemCounts: [4, 2, 4, 2], results: [2302], resultCounts: [1], preTechId: 1102, iconIndex: 111, iconPath: 'Icons/ItemRecipe/smelter', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 45, name: '制造台 Mk.I', gridIndex: 2301, type: 4, timeSpend: 120, items: [1101, 1201, 1301], itemCounts: [4, 8, 4], results: [2303], resultCounts: [1], preTechId: 1101, iconIndex: 112, iconPath: 'Icons/ItemRecipe/assembler-1', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 46, name: '制造台 Mk.II', gridIndex: 2302, type: 4, timeSpend: 180, items: [2303, 1303, 1203], itemCounts: [1, 4, 4], results: [2304], resultCounts: [1], preTechId: 1301, iconIndex: 113, iconPath: 'Icons/ItemRecipe/assembler-2', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 47, name: '制造台 Mk.III', gridIndex: 2303, type: 4, timeSpend: 240, items: [2304, 1305, 1205], itemCounts: [1, 2, 4], results: [2305], resultCounts: [1], preTechId: 1312, iconIndex: 114, iconPath: 'Icons/ItemRecipe/assembler-3', sourceModGuid: 'vanilla', isVanilla: true },
      { id: 10, name: '矩阵研究站', gridIndex: 2401, type: 4, timeSpend: 180, items: [1101, 1301, 1202], itemCounts: [8, 4, 4], results: [2901], resultCounts: [1], preTechId: 1002, iconIndex: 120, iconPath: 'Icons/ItemRecipe/lab', sourceModGuid: 'vanilla', isVanilla: true },

      // Sample Mod Recipes (Tab 3 + Unplaced + Optional Conflict)
      { id: 901, name: '量子晶圆', gridIndex: 3101, type: 4, timeSpend: 240, items: [1105, 1305], itemCounts: [4, 1], results: [9101], resultCounts: [2], preTechId: 1901, iconIndex: 201, iconPath: 'Assets/quantum/wafer', sourceModGuid: 'com.example.quantum', isVanilla: false },
      { id: 902, name: '相干光子核', gridIndex: 3102, type: 5, timeSpend: 300, items: [9101, 1205], itemCounts: [2, 1], results: [9102], resultCounts: [1], preTechId: 1902, iconIndex: 202, iconPath: 'Assets/quantum/photon-core', sourceModGuid: 'com.example.quantum', isVanilla: false },
      { id: 903, name: '纠缠总线', gridIndex: 3103, type: 4, timeSpend: 180, items: [9101, 1303], itemCounts: [2, 2], results: [9103], resultCounts: [2], preTechId: 1902, iconIndex: 203, iconPath: 'Assets/quantum/entangled-bus', sourceModGuid: 'com.example.quantum', isVanilla: false },
      { id: 904, name: '量子制造台', gridIndex: 3201, type: 4, timeSpend: 420, items: [2305, 9102, 9103], itemCounts: [1, 2, 4], results: [9104], resultCounts: [1], preTechId: 1903, iconIndex: 204, iconPath: 'Assets/quantum/assembler', sourceModGuid: 'com.example.quantum', isVanilla: false },
      { id: 905, name: '相位校准仪', gridIndex: 0, type: 4, timeSpend: 360, items: [9102, 1304], itemCounts: [1, 2], results: [9105], resultCounts: [1], preTechId: 1903, iconIndex: 205, iconPath: 'Assets/quantum/calibrator', sourceModGuid: 'com.example.quantum', isVanilla: false },
      { id: 921, name: '高效铁块冶炼 (轨道)', gridIndex: withConflicts ? 1101 : 3301, type: 1, timeSpend: 30, items: [1001], itemCounts: [2], results: [1101], resultCounts: [3], preTechId: 1911, iconIndex: 211, iconPath: 'Assets/orbital/ballast', sourceModGuid: 'com.example.orbital', isVanilla: false },
      { id: 922, name: '天梯碳缆', gridIndex: withConflicts ? 3101 : 3302, type: 4, timeSpend: 240, items: [1103, 1106], itemCounts: [4, 2], results: [9202], resultCounts: [2], preTechId: 1911, iconIndex: 212, iconPath: 'Assets/orbital/cable', sourceModGuid: 'com.example.orbital', isVanilla: false },
      { id: 923, name: '轨道锚定站', gridIndex: 0, type: 4, timeSpend: 600, items: [9201, 9202, 9103], itemCounts: [10, 8, 4], results: [9203], resultCounts: [1], preTechId: 1912, iconIndex: 213, iconPath: 'Assets/orbital/anchor', sourceModGuid: 'com.example.orbital', isVanilla: false }
    ];

    var techs = [
      // Technology Page (page = 0)
      { id: 1001, name: '戴森球计划', page: 0, x: 0, y: 0, isHidden: false, preTechs: [], preTechsImplicit: [], unlockRecipes: [1, 2, 3], hashNeeded: 60, items: [], itemPoints: [], iconIndex: 400, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1002, name: '电磁学', page: 0, x: 4, y: 0, isHidden: false, preTechs: [1001], preTechsImplicit: [], unlockRecipes: [5, 6, 7, 8, 9, 10, 48, 50], hashNeeded: 1200, items: [6001], itemPoints: [10], iconIndex: 401, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1101, name: '基础组装工艺', page: 0, x: 8, y: 4, isHidden: false, preTechs: [1002], preTechsImplicit: [], unlockRecipes: [45], hashNeeded: 1800, items: [6001], itemPoints: [10], iconIndex: 402, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1102, name: '自动化冶金', page: 0, x: 8, y: 0, isHidden: false, preTechs: [1002], preTechsImplicit: [], unlockRecipes: [56, 59, 63], hashNeeded: 2400, items: [6001], itemPoints: [10], iconIndex: 403, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1201, name: '电磁驱动', page: 0, x: 8, y: -4, isHidden: false, preTechs: [1002], preTechsImplicit: [], unlockRecipes: [97], hashNeeded: 2400, items: [6001], itemPoints: [10], iconIndex: 404, sourceModGuid: 'vanilla', isVanilla: true },

      { id: 1111, name: '高效电浆控制', page: 0, x: 12, y: 4, isHidden: false, preTechs: [1101, 1102], preTechsImplicit: [], unlockRecipes: [18], hashNeeded: 7200, items: [6001], itemPoints: [10], iconIndex: 405, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1103, name: '钛金属冶炼', page: 0, x: 12, y: 0, isHidden: false, preTechs: [1102], preTechsImplicit: [], unlockRecipes: [65], hashNeeded: 7200, items: [6001, 6002], itemPoints: [10, 10], iconIndex: 406, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1202, name: '磁悬浮技术', page: 0, x: 12, y: -4, isHidden: false, preTechs: [1201], preTechsImplicit: [], unlockRecipes: [98], hashNeeded: 9600, items: [6001, 6002], itemPoints: [10, 10], iconIndex: 407, sourceModGuid: 'vanilla', isVanilla: true },

      { id: 1301, name: '半导体材料', page: 0, x: 16, y: 4, isHidden: false, preTechs: [1111], preTechsImplicit: [], unlockRecipes: [46, 51, 53], hashNeeded: 14400, items: [6001, 6002], itemPoints: [10, 10], iconIndex: 408, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1121, name: '晶体冶炼', page: 0, x: 16, y: 0, isHidden: false, preTechs: [1103], preTechsImplicit: [], unlockRecipes: [27], hashNeeded: 18000, items: [6001, 6002], itemPoints: [10, 10], iconIndex: 409, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1203, name: '超级磁场发生器', page: 0, x: 16, y: -4, isHidden: false, preTechs: [1202], preTechsImplicit: [], unlockRecipes: [103], hashNeeded: 18000, items: [6002, 6003], itemPoints: [10, 10], iconIndex: 410, sourceModGuid: 'vanilla', isVanilla: true },

      { id: 1302, name: '信息矩阵', page: 0, x: 20, y: 2, isHidden: false, preTechs: [1301, 1121], preTechsImplicit: [], unlockRecipes: [55], hashNeeded: 28800, items: [6001, 6002, 6003], itemPoints: [10, 10, 10], iconIndex: 411, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1311, name: '位面过滤技术', page: 0, x: 20, y: -2, isHidden: false, preTechs: [1121, 1203], preTechsImplicit: [], unlockRecipes: [38], hashNeeded: 36000, items: [6002, 6003, 6004], itemPoints: [10, 10, 10], iconIndex: 412, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 1312, name: '量子芯片', page: 0, x: 24, y: 0, isHidden: false, preTechs: [1302, 1311], preTechsImplicit: [], unlockRecipes: [47, 52], hashNeeded: 54000, items: [6003, 6004], itemPoints: [10, 10], iconIndex: 413, sourceModGuid: 'vanilla', isVanilla: true },

      // Mod Techs on Page 0
      { id: 1901, name: '量子晶圆光刻', page: 0, x: 28, y: 3, isHidden: false, preTechs: withConflicts ? [1312, 1903] : [1312], preTechsImplicit: [], unlockRecipes: [901], hashNeeded: 72000, items: [6003, 6004], itemPoints: [10, 10], iconIndex: 420, sourceModGuid: 'com.example.quantum', isVanilla: false },
      { id: 1902, name: '相干光子工程', page: 0, x: 32, y: 3, isHidden: false, preTechs: [1901], preTechsImplicit: [1203], unlockRecipes: [902, 903], hashNeeded: 96000, items: [6003, 6004], itemPoints: [10, 10], iconIndex: 421, sourceModGuid: 'com.example.quantum', isVanilla: false },
      { id: 1903, name: '量子工业组装', page: 0, x: 36, y: 3, isHidden: false, preTechs: [1902], preTechsImplicit: [], unlockRecipes: [904, 905], hashNeeded: 120000, items: [6004], itemPoints: [20], iconIndex: 422, sourceModGuid: 'com.example.quantum', isVanilla: false },

      { id: 1911, name: '轨道冶金与缆索', page: 0, x: withConflicts ? 28.5 : 28, y: withConflicts ? 2.5 : -3, isHidden: false, preTechs: withConflicts ? [1312, 9999] : [1312], preTechsImplicit: [], unlockRecipes: [921, 922], hashNeeded: 80000, items: [6003, 6004], itemPoints: [10, 10], iconIndex: 423, sourceModGuid: 'com.example.orbital', isVanilla: false },
      { id: 1912, name: '同步轨道锚定', page: 0, x: 32, y: -3, isHidden: true, preTechs: [1911], preTechsImplicit: [1902], unlockRecipes: [923], hashNeeded: 140000, items: [6004], itemPoints: [25], iconIndex: 424, sourceModGuid: 'com.example.orbital', isVanilla: false },

      // Upgrades Page (page = 1)
      { id: 2101, name: '机甲核心 Lv.1', page: 1, x: 0, y: 4, isHidden: false, preTechs: [], preTechsImplicit: [1002], unlockRecipes: [], hashNeeded: 3600, items: [6001], itemPoints: [10], iconIndex: 450, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 2102, name: '机甲核心 Lv.2', page: 1, x: 4, y: 4, isHidden: false, preTechs: [2101], preTechsImplicit: [], unlockRecipes: [], hashNeeded: 14400, items: [6001, 6002], itemPoints: [10, 10], iconIndex: 451, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 2201, name: '机械框架 Lv.1', page: 1, x: 0, y: 0, isHidden: false, preTechs: [], preTechsImplicit: [1101], unlockRecipes: [], hashNeeded: 4800, items: [6001], itemPoints: [10], iconIndex: 452, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 2301, name: '量子无人机调度', page: 1, x: 4, y: 0, isHidden: false, preTechs: [2201], preTechsImplicit: [1901], unlockRecipes: [], hashNeeded: 36000, items: [6003, 6004], itemPoints: [10, 10], iconIndex: 453, sourceModGuid: 'com.example.quantum', isVanilla: false }
    ];

    var signals = [
      { id: 401, name: '箭头上', iconIndex: 501, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 402, name: '箭头下', iconIndex: 502, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 501, name: '电力警告', iconIndex: 503, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 502, name: '物流缺料', iconIndex: 504, sourceModGuid: 'vanilla', isVanilla: true },
      { id: 601, name: '量子态告警', iconIndex: 510, sourceModGuid: 'com.example.quantum', isVanilla: false },
      { id: 602, name: '轨道同步标记', iconIndex: 511, sourceModGuid: 'com.example.orbital', isVanilla: false }
    ];

    return {
      schemaVersion: 1,
      exportedAt: '2026-01-01T00:00:00.000Z',
      gameVersion: '0.10.32 (Demo)',
      iconSet: {
        gridCount: 32,
        iconSize: 80,
        atlasFile: 'layout-iconset.png',
        originBottomLeft: true
      },
      tabs: tabs,
      items: items,
      recipes: recipes,
      techs: techs,
      signals: signals
    };
  }

  NS.DemoData = {
    build: buildDemoSnapshot
  };
})(window);
