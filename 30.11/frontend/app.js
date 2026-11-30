const grid = document.getElementById('grid');
const fileInput = document.getElementById('fileInput');
const uploadLabel = document.getElementById('uploadLabel');
const uploadProgress = document.getElementById('uploadProgress');
const uploadProgressBar = document.getElementById('uploadProgressBar');
const searchInput = document.getElementById('searchInput');
const sortSelect = document.getElementById('sortSelect');
const tagsBar = document.getElementById('tagsBar');
const dropOverlay = document.getElementById('dropOverlay');
const toastsEl = document.getElementById('toasts');

// Статистика
const statTotal = document.getElementById('statTotal');
const statFav = document.getElementById('statFav');
const statSize = document.getElementById('statSize');
const statTags = document.getElementById('statTags');

// Массовые действия
const bulkBar = document.getElementById('bulkBar');
const bulkCount = document.getElementById('bulkCount');
const bulkClear = document.getElementById('bulkClear');
const bulkDelete = document.getElementById('bulkDelete');

// Лайтбокс
const lightbox = document.getElementById('lightbox');
const lbImage = document.getElementById('lbImage');
const lbDimensions = document.getElementById('lbDimensions');
const lbFavBtn = document.getElementById('lbFavBtn');
const lbNameInput = document.getElementById('lbNameInput');
const lbTagsInput = document.getElementById('lbTagsInput');
const lbSaveMeta = document.getElementById('lbSaveMeta');
const lbSize = document.getElementById('lbSize');
const lbDate = document.getElementById('lbDate');
const lbDownload = document.getElementById('lbDownload');
const lbDelete = document.getElementById('lbDelete');
const lbClose = document.getElementById('lbClose');
const lbPrev = document.getElementById('lbPrev');
const lbNext = document.getElementById('lbNext');

// Переключатели вида и темы
const layoutToggle = document.getElementById('layoutToggle');
const themeToggle = document.getElementById('themeToggle');
const iconSun = document.getElementById('iconSun');
const iconMoon = document.getElementById('iconMoon');

let allImages = [];
let visibleImages = [];
let selectedIds = new Set();
let activeFilter = 'all'; // 'all' | 'fav'
let activeTag = '';
let activeIndex = -1;
let dragCounter = 0;

function escapeHtml(s) {
  return String(s).replace(/[&<>"']/g, c => ({
    '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
  }[c]));
}

function formatBytes(bytes) {
  if (!bytes || bytes <= 0) return '0 Б';
  const units = ['Б', 'КБ', 'МБ', 'ГБ'];
  const i = Math.min(Math.floor(Math.log(bytes) / Math.log(1024)), units.length - 1);
  const v = bytes / Math.pow(1024, i);
  return `${v >= 10 || i === 0 ? v.toFixed(0) : v.toFixed(1)} ${units[i]}`;
}

function formatDate(iso) {
  if (!iso) return '—';
  const d = new Date(iso);
  return Number.isNaN(d.getTime()) ? '—' : d.toLocaleString('ru-RU', {
    day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit'
  });
}

function showToast(msg, isError = false) {
  const el = document.createElement('div');
  el.className = `toast${isError ? ' error' : ''}`;
  el.textContent = msg;
  toastsEl.appendChild(el);
  setTimeout(() => el.remove(), 3400);
}

async function refreshStats() {
  try {
    const res = await fetch('/api/stats');
    if (!res.ok) return;
    const stats = await res.json();
    statTotal.textContent = stats.totalCount;
    statFav.textContent = stats.favoriteCount;
    statSize.textContent = formatBytes(stats.totalSizeBytes);
    statTags.textContent = stats.allTags.length;

    if (stats.allTags.length === 0) {
      tagsBar.classList.add('hidden');
      tagsBar.innerHTML = '';
    } else {
      tagsBar.classList.remove('hidden');
      tagsBar.innerHTML = stats.allTags.map(t => `
        <button type="button" class="tag-chip ${activeTag.toLowerCase() === t.toLowerCase() ? 'active' : ''}" data-tag="${escapeHtml(t)}">
          #${escapeHtml(t)}
        </button>
      `).join('');
    }
  } catch { /* тихо игнорируем */ }
}

function updateBulkBar() {
  if (selectedIds.size === 0) {
    bulkBar.classList.add('hidden');
  } else {
    bulkBar.classList.remove('hidden');
    bulkCount.textContent = `Выбрано: ${selectedIds.size}`;
  }
}

function getFilteredImages() {
  const q = searchInput.value.trim().toLowerCase();
  const sort = sortSelect.value;

  const list = allImages.filter(img => {
    if (activeFilter === 'fav' && !img.isFavorite) return false;
    if (activeTag && !img.tags.some(t => t.toLowerCase() === activeTag.toLowerCase())) return false;
    if (q) {
      const inName = img.name.toLowerCase().includes(q);
      const inTags = img.tags.some(t => t.toLowerCase().includes(q));
      if (!inName && !inTags) return false;
    }
    return true;
  });

  list.sort((a, b) => {
    if (sort === 'oldest') return a.id - b.id;
    if (sort === 'name_asc') return a.name.localeCompare(b.name, 'ru');
    if (sort === 'size_desc') return b.sizeBytes - a.sizeBytes;
    return b.id - a.id;
  });

  return list;
}

function renderGrid() {
  visibleImages = getFilteredImages();

  if (visibleImages.length === 0) {
    grid.innerHTML = `<div class="empty"><p>Изображений по выбранным фильтрам не найдено.</p></div>`;
    return;
  }

  grid.innerHTML = visibleImages.map((img, idx) => {
    const isSelected = selectedIds.has(img.id);
    const dims = img.width && img.height ? `${img.width}×${img.height}` : formatBytes(img.sizeBytes);
    return `
      <div class="card ${isSelected ? 'selected' : ''}" data-index="${idx}" data-id="${img.id}">
        <div class="card-top-actions">
          <button type="button" class="select-check" data-action="select" title="Выделить">✓</button>
          <button type="button" class="card-fav-btn ${img.isFavorite ? 'active' : ''}" data-action="fav" title="В избранное">♥</button>
        </div>
        <img src="${escapeHtml(img.thumbUrl)}" alt="${escapeHtml(img.name)}" loading="lazy">
        <div class="card-overlay">
          <div class="card-title">${escapeHtml(img.name)}</div>
          <div class="card-sub">${dims} · ${formatBytes(img.sizeBytes)}</div>
        </div>
      </div>
    `;
  }).join('');
}

async function loadAll() {
  try {
    const res = await fetch('/api/images');
    if (!res.ok) throw new Error('Ошибка загрузки данных');
    allImages = await res.json();
    renderGrid();
    await refreshStats();
  } catch (err) {
    showToast(err.message, true);
  }
}

async function toggleFavorite(id) {
  const item = allImages.find(x => x.id === id);
  if (!item) return;

  const res = await fetch(`/api/images/${id}`, {
    method: 'PATCH',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ isFavorite: !item.isFavorite })
  });

  if (!res.ok) return;
  const updated = await res.json();
  Object.assign(item, updated);
  renderGrid();
  await refreshStats();

  if (activeIndex >= 0 && visibleImages[activeIndex]?.id === id) {
    lbFavBtn.classList.toggle('active', item.isFavorite);
  }
}

async function uploadFiles(files) {
  const valid = Array.from(files || []).filter(f => f.type.startsWith('image/'));
  if (!valid.length) return;

  uploadLabel.classList.add('disabled');
  uploadProgress.classList.remove('hidden');
  uploadProgressBar.style.width = '0%';

  let okCount = 0;
  for (let i = 0; i < valid.length; i++) {
    const fd = new FormData();
    fd.append('file', valid[i]);
    const res = await fetch('/api/images', { method: 'POST', body: fd });
    if (res.ok) okCount++;
    else showToast(`${valid[i].name}: ${await res.text()}`, true);
    uploadProgressBar.style.width = `${Math.round(((i + 1) / valid.length) * 100)}%`;
  }

  uploadLabel.classList.remove('disabled');
  setTimeout(() => uploadProgress.classList.add('hidden'), 400);

  if (okCount > 0) {
    showToast(`Загружено: ${okCount}`);
    await loadAll();
  }
}

// Лайтбокс
function openLightbox(index) {
  if (index < 0 || index >= visibleImages.length) return;
  activeIndex = index;
  const item = visibleImages[index];

  lbImage.src = item.url;
  lbDimensions.textContent = item.width && item.height ? `${item.width} × ${item.height} px` : 'Оригинал';
  lbFavBtn.classList.toggle('active', item.isFavorite);
  lbNameInput.value = item.name;
  lbTagsInput.value = item.tags.join(', ');
  lbSize.textContent = formatBytes(item.sizeBytes);
  lbDate.textContent = formatDate(item.createdAt);
  lbDownload.href = `/api/images/${item.id}/download`;

  lbPrev.classList.toggle('hidden', index === 0);
  lbNext.classList.toggle('hidden', index === visibleImages.length - 1);
  lightbox.classList.remove('hidden');
}

function closeLightbox() {
  lightbox.classList.add('hidden');
  lbImage.src = '';
  activeIndex = -1;
}

// События сетки
grid.addEventListener('click', async (e) => {
  const card = e.target.closest('.card');
  if (!card) return;
  const id = Number(card.dataset.id);
  const action = e.target.dataset.action;

  if (action === 'select') {
    e.stopPropagation();
    if (selectedIds.has(id)) selectedIds.delete(id);
    else selectedIds.add(id);
    updateBulkBar();
    renderGrid();
    return;
  }

  if (action === 'fav') {
    e.stopPropagation();
    await toggleFavorite(id);
    return;
  }

  openLightbox(Number(card.dataset.index));
});

// Фильтры и теги
document.querySelectorAll('.tab-btn').forEach(btn => {
  btn.addEventListener('click', () => {
    document.querySelectorAll('.tab-btn').forEach(b => b.classList.remove('active'));
    btn.classList.add('active');
    activeFilter = btn.dataset.filter;
    renderGrid();
  });
});

tagsBar.addEventListener('click', (e) => {
  const chip = e.target.closest('.tag-chip');
  if (!chip) return;
  const tag = chip.dataset.tag;
  activeTag = activeTag.toLowerCase() === tag.toLowerCase() ? '' : tag;
  renderGrid();
  refreshStats();
});

searchInput.addEventListener('input', renderGrid);
sortSelect.addEventListener('change', renderGrid);

// Массовые операции
bulkClear.addEventListener('click', () => {
  selectedIds.clear();
  updateBulkBar();
  renderGrid();
});

bulkDelete.addEventListener('click', async () => {
  if (!selectedIds.size) return;
  const ids = Array.from(selectedIds);
  const res = await fetch('/api/images/bulk-delete', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ ids })
  });
  if (res.ok) {
    selectedIds.clear();
    updateBulkBar();
    showToast(`Удалено файлов: ${ids.length}`);
    await loadAll();
  }
});

// Действия в лайтбоксе
lbClose.addEventListener('click', closeLightbox);
lbPrev.addEventListener('click', () => openLightbox(activeIndex - 1));
lbNext.addEventListener('click', () => openLightbox(activeIndex + 1));
lbFavBtn.addEventListener('click', () => {
  if (activeIndex >= 0) toggleFavorite(visibleImages[activeIndex].id);
});

lbSaveMeta.addEventListener('click', async () => {
  if (activeIndex < 0) return;
  const item = visibleImages[activeIndex];
  const tags = lbTagsInput.value.split(',').map(t => t.trim()).filter(Boolean);

  const res = await fetch(`/api/images/${item.id}`, {
    method: 'PATCH',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ name: lbNameInput.value.trim(), tags })
  });

  if (!res.ok) {
    showToast(await res.text(), true);
    return;
  }

  const updated = await res.json();
  Object.assign(allImages.find(x => x.id === item.id), updated);
  renderGrid();
  await refreshStats();
  showToast('Изменения сохранены');
});

lbDelete.addEventListener('click', async () => {
  if (activeIndex < 0) return;
  const item = visibleImages[activeIndex];
  const res = await fetch(`/api/images/${item.id}`, { method: 'DELETE' });
  if (res.ok) {
    selectedIds.delete(item.id);
    updateBulkBar();
    closeLightbox();
    showToast('Изображение удалено');
    await loadAll();
  }
});

// Вид сетки и тема
layoutToggle.addEventListener('click', () => {
  grid.classList.toggle('masonry');
});

function setTheme(theme) {
  document.documentElement.setAttribute('data-theme', theme);
  localStorage.setItem('pv-theme', theme);
  iconSun.classList.toggle('hidden', theme === 'dark');
  iconMoon.classList.toggle('hidden', theme !== 'dark');
}

themeToggle.addEventListener('click', () => {
  const cur = document.documentElement.getAttribute('data-theme');
  setTheme(cur === 'dark' ? 'light' : 'dark');
});

// Загрузка и Drag & Drop
fileInput.addEventListener('change', async (e) => {
  await uploadFiles(e.target.files);
  e.target.value = '';
});

window.addEventListener('dragenter', (e) => {
  if (!e.dataTransfer?.types?.includes('Files')) return;
  dragCounter++;
  dropOverlay.classList.add('active');
});

window.addEventListener('dragleave', () => {
  dragCounter = Math.max(0, dragCounter - 1);
  if (dragCounter === 0) dropOverlay.classList.remove('active');
});

window.addEventListener('dragover', (e) => {
  if (e.dataTransfer?.types?.includes('Files')) e.preventDefault();
});

window.addEventListener('drop', async (e) => {
  e.preventDefault();
  dragCounter = 0;
  dropOverlay.classList.remove('active');
  if (e.dataTransfer?.files?.length) await uploadFiles(e.dataTransfer.files);
});

document.addEventListener('keydown', (e) => {
  if (lightbox.classList.contains('hidden')) return;
  if (e.key === 'Escape') closeLightbox();
  if (e.key === 'ArrowLeft' && document.activeElement.tagName !== 'INPUT') openLightbox(activeIndex - 1);
  if (e.key === 'ArrowRight' && document.activeElement.tagName !== 'INPUT') openLightbox(activeIndex + 1);
});

setTheme(localStorage.getItem('pv-theme') || 'dark');
loadAll();