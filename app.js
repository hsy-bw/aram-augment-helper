const DATA_ROOT = 'https://raw.githubusercontent.com/czgreat/aramhex-data/main/';
const FALLBACK_PATCH = 'patches/16.24/normal';
const $ = (id) => document.getElementById(id);
const state = { champions: {}, augments: {}, heroAugments: {}, meta: {}, patch: '', championId: localStorage.getItem('mayhem-champion') || '', selected: [], busy: false };
const rarityNames = { prismatic: '棱彩', gold: '黄金', silver: '白银' };
const chinesePercent = (value) => `${(value * 100).toFixed(1)}%`;
const num = (value) => new Intl.NumberFormat('zh-CN').format(value || 0);

async function getJson(url) {
  const response = await fetch(url, { cache: 'no-cache' });
  if (!response.ok) throw new Error(`数据请求失败 (${response.status})`);
  return response.json();
}

async function loadData() {
  if (state.busy) return;
  state.busy = true;
  $('data-status').textContent = '正在更新公开数据';
  try {
    const latest = await getJson(`${DATA_ROOT}latest.json`);
    const root = DATA_ROOT + (latest.path || FALLBACK_PATCH);
    const [champions, augments, heroAugments, meta] = await Promise.all([
      getJson(`${root}/heroes.json`), getJson(`${root}/augments.json`), getJson(`${root}/hero_augments.json`),
      getJson(`${root}/meta.json`)
    ]);
    state.champions = champions; state.augments = augments; state.heroAugments = heroAugments;
    state.meta = meta; state.patch = latest.patch || '当前';
    if (!state.champions[state.championId]) state.championId = Object.keys(champions).find(id => champions[id].name === '亚索') || Object.keys(champions)[0];
    localStorage.setItem('mayhem-champion', state.championId);
    $('data-status').textContent = '公开数据已连接';
    $('patch-label').textContent = `PATCH ${state.patch}`;
    $('source-line').innerHTML = `数据来源：<a href="https://github.com/czgreat/aramhex-data" target="_blank" rel="noreferrer">github.com/czgreat/aramhex-data</a> · ${new Date(latest.snapshot_at).toLocaleString('zh-CN',{timeZone:'Asia/Shanghai',month:'2-digit',day:'2-digit'})} 快照`;
    render();
  } catch (error) {
    $('data-status').textContent = '数据暂不可用';
    $('patch-label').textContent = '网络连接后重试';
    $('source-line').textContent = '公开数据未载入；请检查网络后刷新';
    toast('无法连接公开数据源，请稍后刷新重试');
    console.error(error);
  } finally { state.busy = false; }
}

function selectedChampion() { return state.champions[state.championId] || null; }
function championAugments() { return state.heroAugments[state.championId] || {}; }
function getAugmentRows() {
  const base = selectedChampion()?.win_rate ?? .5;
  return Object.entries(championAugments()).map(([id, row]) => {
    const global = state.augments[id] || {};
    const games = row.games || 0;
    const smoothed = games ? (row.wins + base * 300) / (games + 300) : base;
    const delta = smoothed - base;
    const confidence = row.low_sample || games < 2500 ? 'low' : games < 10000 ? 'mid' : 'high';
    return { id, row, name: global.name || `海克斯 ${id}`, rarity: global.rarity || 'silver', games, base, smoothed, delta, confidence };
  });
}

function renderChampions() {
  const query = $('champion-search').value.trim().toLowerCase();
  const entries = Object.entries(state.champions).filter(([, c]) => !query || c.name.toLowerCase().includes(query) || c.title?.toLowerCase().includes(query)).sort((a,b) => a[1].name.localeCompare(b[1].name,'zh-CN'));
  $('champion-grid').innerHTML = entries.map(([id,c]) => `<button class="champion-card ${id === state.championId ? 'selected' : ''}" data-champion="${id}" title="${c.name} · ${chinesePercent(c.win_rate)}"><span class="champion-avatar">${c.name.slice(0,1)}</span><span class="champion-name">${c.name}</span></button>`).join('') || '<div class="no-results">没有找到这位英雄</div>';
  $('champion-grid').querySelectorAll('[data-champion]').forEach(button => button.addEventListener('click', () => {
    state.championId = button.dataset.champion; state.selected = []; localStorage.setItem('mayhem-champion', state.championId); render();
  }));
  const champion = selectedChampion();
  $('champion-summary').innerHTML = champion ? `<span>${champion.title || '海克斯大乱斗'} <strong>#${champion.rank || '—'}</strong></span><span>英雄胜率 <strong class="summary-win">${chinesePercent(champion.win_rate)}</strong></span>` : '';
}

function cardMarkup(item, index) {
  const diff = item.delta * 100;
  const low = item.confidence === 'low';
  return `<article class="option-card ${index === 0 ? 'best' : ''}">
    <span class="slot-tag">OPTION 0${index+1}</span>${index === 0 ? '<span class="best-tag">推荐</span>' : ''}
    <span class="rarity ${item.rarity}">${rarityNames[item.rarity] || '海克斯'}</span>
    <h3 class="option-name">${item.name}</h3>
    <div class="metric-row"><span class="metric-label">观察胜率</span><strong class="metric-value">${chinesePercent(item.row.win_rate)}</strong></div>
    <div class="metric-row"><span class="metric-label">适配差值</span><strong class="metric-value ${diff >= 0 ? 'positive' : 'negative'}">${diff >= 0 ? '+' : ''}${diff.toFixed(1)} <small>pp</small></strong></div>
    <div class="win-bar"><span style="width:${Math.max(4,Math.min(100,item.row.win_rate*100))}%"></span></div>
    <div class="sample-label ${low ? 'low' : ''}">${low ? '⚠ 小样本 · ' : '样本 · '}${num(item.games)} 局</div>
    <button class="remove-option" data-remove="${item.id}" aria-label="移除 ${item.name}">×</button>
  </article>`;
}

function renderSlots(rows) {
  const chosen = state.selected.map(id => rows.find(r => r.id === id)).filter(Boolean);
  chosen.sort((a,b) => b.delta - a.delta || b.smoothed - a.smoothed);
  const slots = chosen.map(cardMarkup);
  while (slots.length < 3) slots.push('<button class="option-card empty" data-empty><span class="plus">＋</span><span class="empty-label">添加一个候选</span><span class="slot-tag" style="margin-top:10px">EMPTY SLOT</span></button>');
  $('option-slots').innerHTML = slots.join('');
  $('option-slots').querySelectorAll('[data-remove]').forEach(button => button.addEventListener('click', () => { state.selected = state.selected.filter(id => id !== button.dataset.remove); render(); }));
  $('option-slots').querySelectorAll('[data-empty]').forEach(button => button.addEventListener('click', () => $('augment-search').focus()));
}

function renderAugments(rows) {
  const query = $('augment-search').value.trim().toLowerCase();
  const selected = new Set(state.selected);
  const candidates = rows.filter(r => !selected.has(r.id) && (!query || r.name.toLowerCase().includes(query))).sort((a,b) => b.delta - a.delta || b.smoothed - a.smoothed);
  $('library-count').textContent = `${rows.length} 项可选`;
  const shown = candidates.slice(0, query ? 80 : 30);
  $('augment-list').innerHTML = shown.length ? shown.map(item => `<div class="augment-row"><div class="augment-label"><span class="rarity-dot ${item.rarity}"></span><strong>${item.name}</strong></div><div class="augment-stats"><strong>${chinesePercent(item.row.win_rate)} <span style="color:${item.delta >= 0 ? 'var(--green)' : 'var(--red)'}">${item.delta >= 0 ? '+' : ''}${(item.delta*100).toFixed(1)}</span></strong><small>${num(item.games)} 局${item.confidence === 'low' ? ' · 小样本' : ''}</small></div><button class="add-button" data-add="${item.id}" aria-label="加入 ${item.name}" ${state.selected.length >= 3 ? 'disabled' : ''}>＋</button></div>`).join('') : '<div class="no-results">没有匹配的海克斯</div>';
  $('augment-list').querySelectorAll('[data-add]').forEach(button => button.addEventListener('click', () => {
    if (state.selected.length >= 3) { toast('最多比较三个候选'); return; }
    state.selected.push(button.dataset.add); $('augment-search').value = ''; render();
  }));
}

function render() {
  if (!Object.keys(state.champions).length) return;
  const rows = getAugmentRows();
  renderChampions(); renderSlots(rows); renderAugments(rows);
}

let toastTimer;
function toast(message) { const el = $('toast'); el.textContent = message; el.classList.add('show'); clearTimeout(toastTimer); toastTimer = setTimeout(() => el.classList.remove('show'), 2600); }

$('champion-search').addEventListener('input', renderChampions);
$('augment-search').addEventListener('input', () => renderAugments(getAugmentRows()));
$('clear-options').addEventListener('click', () => { state.selected = []; render(); });
$('refresh').addEventListener('click', loadData);
document.addEventListener('keydown', event => { if (event.key === '/' && !['INPUT','TEXTAREA'].includes(document.activeElement.tagName)) { event.preventDefault(); $('champion-search').focus(); } });
loadData();

