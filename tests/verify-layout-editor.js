'use strict';

const assert = require('node:assert/strict');
global.window = {};
require('../tools/DSPCore.LayoutEditor/js/store.js');
require('../tools/DSPCore.LayoutEditor/js/exporter.js');
const { Store, Exporter } = window.DSPLayoutEditor;
const store = new Store();
store.loadSnapshot({
  tabs: [{ slot: 4, id: 'other:build', title: 'Factory', ownerModGuid: 'other' }],
  items: [{ id: 1101, sourceModGuid: 'vanilla', name: 'iron\nore', gridIndex: 1101 }],
  recipes: [{ id: 1, name: 'recipe', gridIndex: 1102 }],
  techs: [{ id: 1001, name: 'old', sourceModGuid: 'vanilla', x: 1, y: 1, hashNeeded: 10 }]
});
const state = store.state;
state.tabs.push({ slot: 3, id: 'owner:tab', title: 'Test', ownerModGuid: 'owner', iconPath: 'tab.png' });
state.items[0].gridIndex = 3101;
state.items[0].buildIndex = 203;
state.recipes[0].gridIndex = 4201;
Object.assign(state.techs[0], {
  name: 'A "quoted"\nname\u2028end', x: 1.125, page: 1, isHidden: true,
  preTechs: [1951, 1002], preTechsImplicit: [1952], unlockRecipes: [1]
});
for (const id of [1951, 1952]) {
  state.techs.push({
    id, name: 'new ' + id, sourceModGuid: 'owner', x: id - 1950, y: 2,
    page: 1, isHidden: true, items: [6001], itemPoints: [10], hashNeeded: 100,
    preTechs: id === 1951 ? [1952] : [], preTechsImplicit: [1002], unlockRecipes: [1]
  });
}
const exporter = Object.assign(Object.create(Exporter.prototype), {
  store, modFilter: '__modified__', csharpPhase: 'DataUpdates'
});
const code = exporter.generateCSharp();
assert.ok(code.includes('internal static class LayoutOverrides'));
assert.deepEqual(JSON.parse(exporter.generateFullRevisedTables()).iconSet, state.iconSet);
for (const snippet of [
  'mod.RegisterTab("tab"', 'GridIndexes.From(tab3, row: 1, index: 1)',
  'Tabs.TryGetSlot("other:build", out var recipe1Tab)', 'GridIndexes.From(recipe1Tab, row: 2, index: 1)',
  'tech1001.Name = "A \\"quoted\\"\\nname\\u2028end";', 'tech1001.RefreshTranslation()',
  'TryGetTechId("tech-1951", out int pre1001_1951)', 'new[] { pre1001_1951, 1002 }',
  'data.CreateTech("tech-1951").Name("new 1951")', 'SetPreTechsImplicit(pre1001_1952)', '.PreTech("tech-1952")', '.Matrix(6001, 10)'
]) assert.ok(code.includes(snippet), snippet);
assert.deepEqual(JSON.parse(exporter.generateIncrementalPatch()).techs[1].itemPoints, [10]);
exporter.modFilter = 'vanilla';
assert.ok(exporter.generateCSharp().includes('Tabs.TryGetSlot("owner:tab", out var item1101Tab)'));
assert.ok(exporter.generateCSharp().includes('TryGetTechId("owner:tech-1951"'));
if (process.argv.includes('--emit')) {
  console.log(code);
} else console.log('[PASS] Layout editor export');
