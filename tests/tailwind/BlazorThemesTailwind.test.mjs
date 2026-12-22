import assert from 'node:assert/strict';
import { after, test } from 'node:test';
import { execFileSync } from 'node:child_process';
import { readFileSync, rmSync, mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { runInThisContext } from 'node:vm';
import { fileURLToPath } from 'node:url';

const testDirectory = dirname(fileURLToPath(import.meta.url));
const repositoryRoot = resolve(testDirectory, '../..');
const resolverPath = join(repositoryRoot, 'BlazorThemes/wwwroot/BlazorThemesThemeResolver.js');
const servicePath = join(repositoryRoot, 'BlazorThemes/wwwroot/BlazorThemesJsService.js');
const inputPath = join(testDirectory, 'app.css');
const tailwindCli = join(testDirectory, 'node_modules/.bin/tailwindcss');

const attributes = new Map();
const classes = new Set(['application-shell']);
const properties = new Map();
const storage = new Map([['theme', 'auto']]);
const mediaListeners = new Set();
const headElements = [];
const windowListeners = new Map();
const documentListeners = new Map();
const tokenNames = ['primary', 'secondary', 'accent', 'background', 'surface', 'foreground', 'muted', 'border'];
let systemTheme = 'dark';
attributes.set('data-application', 'preserve');

const root = {
    classList: {
        add: value => classes.add(value),
        remove: value => classes.delete(value),
        toggle(value, enabled) {
            if (enabled) {
                classes.add(value);
            } else {
                classes.delete(value);
            }
        },
        contains: value => classes.has(value)
    },
    style: {
        setProperty: (name, value) => properties.set(name, value),
        removeProperty: name => properties.delete(name)
    },
    setAttribute: (name, value) => attributes.set(name, value),
    getAttribute: name => attributes.get(name) ?? null
};

globalThis.document = {
    currentScript: {
        dataset: {
            blazorThemesBootstrap: '',
            storageKey: 'theme',
            attributeName: 'data-theme',
            enableSystem: 'true',
            themes: '["light","dark","auto"]'
        }
    },
    documentElement: root,
    addEventListener: (name, listener) => documentListeners.set(name, listener),
    removeEventListener: name => documentListeners.delete(name),
    querySelector() { return null; },
    createElement() {
        const element = {
            textContent: '',
            style: { setProperty() {} },
            remove() {
                const index = headElements.indexOf(element);
                if (index >= 0) headElements.splice(index, 1);
            }
        };
        return element;
    },
    head: {
        appendChild: element => headElements.push(element)
    }
};

globalThis.localStorage = {
    getItem: key => storage.get(key) ?? null,
    setItem: (key, value) => storage.set(key, value),
    removeItem: key => storage.delete(key)
};

const mediaQuery = {
    get matches() { return systemTheme === 'dark'; },
    addEventListener: (_name, listener) => mediaListeners.add(listener),
    removeEventListener: (_name, listener) => mediaListeners.delete(listener)
};

globalThis.matchMedia = () => mediaQuery;
globalThis.window = {
    matchMedia: () => mediaQuery,
    addEventListener: (name, listener) => windowListeners.set(name, listener),
    removeEventListener: name => windowListeners.delete(name)
};

runInThisContext(readFileSync(resolverPath, 'utf8'), { filename: resolverPath });
document.currentScript = null;
const resolver = globalThis.BlazorThemesThemeResolver;

const serviceSource = readFileSync(servicePath, 'utf8')
    .replace("import './BlazorThemesThemeResolver.js';", '');
const service = await import(`data:text/javascript;base64,${Buffer.from(serviceSource).toString('base64')}`);

const temporaryDirectory = mkdtempSync(join(tmpdir(), 'blazorthemes-tailwind-'));
after(() => {
    service.destroy();
    rmSync(temporaryDirectory, { recursive: true, force: true });
});

test('bootstrap and runtime keep root state, tokens, and system mode aligned', async () => {
    assert.equal(attributes.get('data-theme'), 'dark');
    assert.equal(attributes.get('data-application'), 'preserve');
    assert.equal(classes.has('dark'), true);
    assert.equal(classes.has('application-shell'), true);
    assert.equal(properties.get('--bt-color-background'), '#0f172a');

    storage.set('theme', 'light');
    resolver.initializeFromScript({
        dataset: {
            storageKey: 'theme',
            attributeName: 'data-theme',
            enableSystem: 'true',
            themes: '["light","dark","auto"]'
        }
    });
    assert.equal(attributes.get('data-theme'), 'light');
    assert.equal(classes.has('dark'), false);
    storage.set('theme', 'auto');

    document.currentScript = {
        dataset: {
            blazorThemesBootstrap: '',
            storageKey: 'theme',
            attributeName: 'data-theme',
            enableSystem: 'true',
            forcedTheme: 'light',
            themes: '["light","dark","auto"]'
        }
    };
    resolver.initializeFromScript(document.currentScript);
    document.currentScript = null;

    assert.equal(attributes.get('data-theme'), 'light');
    assert.equal(classes.has('dark'), false);
    assert.equal(classes.has('application-shell'), true);

    service.init({
        themes: ['light', 'dark', 'auto'],
        customThemes: [],
        storageKey: 'theme',
        attributeName: 'data-theme',
        enableSystem: true,
        enableColorScheme: false,
        debounceDelay: 0
    });

    service.setTheme('light');
    await new Promise(resolve => setTimeout(resolve, 5));
    assert.equal(attributes.get('data-theme'), 'light');
    assert.equal(classes.has('dark'), false);
    for (const token of tokenNames) {
        assert.ok(properties.has(`--bt-color-${token}`), `expected light theme token ${token}`);
    }

    systemTheme = 'light';
    service.setTheme('dark');
    await new Promise(resolve => setTimeout(resolve, 5));
    assert.equal(attributes.get('data-theme'), 'dark');
    assert.equal(classes.has('dark'), true);
    assert.equal(properties.get('--bt-color-primary'), '#60a5fa');
    for (const token of tokenNames) {
        assert.ok(properties.has(`--bt-color-${token}`), `expected dark theme token ${token}`);
    }

    service.setTheme('auto');
    await new Promise(resolve => setTimeout(resolve, 5));
    systemTheme = 'light';
    for (const listener of mediaListeners) listener({ matches: false });
    await new Promise(resolve => setTimeout(resolve, 5));
    assert.equal(attributes.get('data-theme'), 'light');
    assert.equal(classes.has('dark'), false);
    assert.equal(service.getThemeState().theme, 'auto');

    systemTheme = 'dark';
    service.forceTheme('dark');
    assert.equal(attributes.get('data-theme'), 'dark');
    assert.equal(classes.has('dark'), true);
    service.clearForcedTheme();
    assert.equal(attributes.get('data-theme'), 'dark');

    storage.set('theme', 'auto');
    systemTheme = 'light';
    const now = new Date();
    const currentMinute = now.getHours() * 60 + now.getMinutes();
    const formatTime = totalMinutes =>
        `${String(Math.floor(totalMinutes / 60) % 24).padStart(2, '0')}:${String(totalMinutes % 60).padStart(2, '0')}`;
    service.setSchedule(formatTime((currentMinute + 5) % 1440), formatTime((currentMinute + 10) % 1440));
    service.enableScheduling(true);
    assert.equal(attributes.get('data-theme'), 'dark');
    service.enableScheduling(false);

    storage.set('theme', 'dark');
    windowListeners.get('storage')({ key: 'theme', newValue: 'dark' });
    await new Promise(resolve => setTimeout(resolve, 5));
    assert.equal(attributes.get('data-theme'), 'dark');

    service.addCustomTheme('midnight', {
        'bt-color-primary': '#a78bfa',
        'bt-color-secondary': '#60a5fa',
        'bt-color-accent': '#22d3ee',
        'bt-color-background': '#111827',
        'bt-color-surface': '#1f2937',
        'bt-color-foreground': '#f9fafb',
        'bt-color-muted': '#9ca3af',
        'bt-color-border': '#374151'
    });
    service.setTheme('midnight');
    await new Promise(resolve => setTimeout(resolve, 5));
    assert.equal(attributes.get('data-theme'), 'midnight');
    assert.equal(classes.has('dark'), false);
    assert.equal(properties.get('--bt-color-primary'), '#a78bfa');
    assert.equal(properties.get('--bt-color-border'), '#374151');
    assert.equal(classes.has('application-shell'), true);
    assert.equal(attributes.get('data-application'), 'preserve');

    service.destroy();
    assert.equal(mediaListeners.size, 0);
    assert.equal(windowListeners.size, 0);
    assert.equal(documentListeners.size, 0);
});

test('Tailwind v4 compiles the semantic utilities and both theme variants', () => {
    const outputPath = join(temporaryDirectory, 'app.css');
    execFileSync(tailwindCli, ['-i', inputPath, '-o', outputPath], {
        cwd: testDirectory,
        stdio: 'pipe'
    });
    const css = readFileSync(outputPath, 'utf8');

    for (const utility of [
        '.bg-background',
        '.bg-surface',
        '.text-foreground',
        '.text-muted',
        '.text-primary',
        '.border-border',
        '.bg-secondary',
        '.bg-accent'
    ]) {
        assert.ok(css.includes(utility), `expected generated utility ${utility}`);
    }

    assert.ok(css.includes('dark\\:bg-slate-950'));
    assert.ok(css.includes('theme-midnight\\:bg-surface'));
    assert.ok(css.includes('var(--bt-color-background'));
    assert.ok(css.includes('.dark'));
});

test('reinitialization does not duplicate browser listeners', () => {
    const options = {
        themes: ['light', 'dark', 'auto'],
        customThemes: [],
        storageKey: 'theme',
        attributeName: 'data-theme',
        enableSystem: true,
        enableColorScheme: false,
        enableScheduling: true,
        debounceDelay: 0
    };

    service.init(options);
    service.init(options);

    assert.equal(mediaListeners.size, 1);
    assert.equal(windowListeners.size, 1);
    assert.equal(documentListeners.size, 1);

    service.destroy();

    assert.equal(mediaListeners.size, 0);
    assert.equal(windowListeners.size, 0);
    assert.equal(documentListeners.size, 0);
});

test('theme changes resolve with complete state and ignore null or unknown options', async () => {
    const options = Object.freeze({
        themes: ['light', 'dark', 'dark', ''],
        customThemes: ['sepia', 'sepia'],
        storageKey: 'theme',
        attributeName: 'data-theme',
        enableSystem: false,
        enableColorScheme: false,
        enableScheduling: true,
        scheduleConfig: null,
        debounceDelay: 5,
        forcedTheme: 'unlisted',
        destroy: 'not-an-option'
    });

    service.init(options);
    const initialState = service.getThemeState();
    assert.deepEqual(initialState.themes, ['light', 'dark', 'sepia']);
    assert.deepEqual(initialState.customThemes, ['sepia']);
    assert.equal(initialState.enableSystem, false);
    assert.equal(initialState.forcedTheme, null);
    assert.deepEqual(initialState.scheduleConfig, {
        lightStart: '06:00',
        darkStart: '18:00',
        timezone: 'local'
    });
    assert.equal(typeof service.destroy, 'function');

    const observed = [];
    const subscription = service.subscribe({
        invokeMethodAsync(_methodName, state) {
            observed.push(state);
            return Promise.resolve();
        }
    });
    const state = await service.setTheme('dark');
    assert.equal(state.theme, 'dark');
    assert.equal(state.enableSystem, false);
    assert.deepEqual(state.customThemes, ['sepia']);
    assert.equal(observed.at(-1).theme, 'dark');
    assert.equal(observed.at(-1).enableSystem, false);
    assert.deepEqual(observed.at(-1).customThemes, ['sepia']);
    subscription.dispose();
});

test('a system event cannot cancel a pending explicit theme selection', async () => {
    storage.set('theme', 'auto');
    systemTheme = 'dark';
    service.init({
        themes: ['light', 'dark', 'auto'],
        customThemes: [],
        storageKey: 'theme',
        attributeName: 'data-theme',
        enableSystem: true,
        enableColorScheme: false,
        debounceDelay: 10
    });

    const pendingSelection = service.setTheme('dark');
    await new Promise(resolve => setTimeout(resolve, 1));
    systemTheme = 'light';
    for (const listener of mediaListeners) listener({ matches: false });

    const state = await pendingSelection;
    await new Promise(resolve => setTimeout(resolve, 20));
    assert.equal(state.theme, 'dark');
    assert.equal(service.getThemeState().theme, 'dark');
    assert.equal(attributes.get('data-theme'), 'dark');
});

test('a C#-debounced selection skips the second JavaScript debounce', async () => {
    systemTheme = 'light';
    storage.set('theme', 'auto');
    service.init({
        themes: ['light', 'dark', 'auto'],
        customThemes: [],
        storageKey: 'theme',
        attributeName: 'data-theme',
        enableSystem: true,
        enableColorScheme: false,
        debounceDelay: 150
    });

    const pendingSelection = service.setTheme('dark', true);
    assert.equal(storage.get('theme'), 'dark');
    const state = await pendingSelection;
    assert.equal(state.theme, 'dark');
});

test('invalid theme selections fail and mutations notify observers', async () => {
    service.init({
        themes: ['light', 'dark', 'auto'],
        customThemes: [],
        storageKey: 'theme',
        attributeName: 'data-theme',
        enableSystem: true,
        enableColorScheme: false,
        debounceDelay: 0
    });

    const startingTheme = service.getThemeState().theme;
    assert.equal(await service.setTheme('missing'), null);
    assert.equal(service.forceTheme('missing'), null);
    assert.equal(service.getThemeState().forcedTheme, null);
    assert.equal(service.getThemeState().theme, startingTheme);

    const observed = [];
    const subscription = service.subscribe({
        invokeMethodAsync(_methodName, state) {
            observed.push(state);
            return Promise.resolve();
        }
    });
    assert.equal(service.addCustomTheme('sepia'), true);
    assert.deepEqual(observed.at(-1).themes, ['light', 'dark', 'auto', 'sepia']);
    service.setSchedule({ lightStart: '07:00', darkStart: '19:00' });
    assert.deepEqual(observed.at(-1).scheduleConfig, {
        lightStart: '07:00',
        darkStart: '19:00',
        timezone: 'local'
    });
    service.enableScheduling(true);
    assert.ok(observed.length >= 3);
    subscription.dispose();
});

test('removing the active custom theme selects an available fallback', async () => {
    storage.set('theme', 'sepia');
    service.init({
        themes: ['sepia', 'dark'],
        customThemes: ['sepia'],
        storageKey: 'theme',
        attributeName: 'data-theme',
        enableSystem: false,
        enableColorScheme: false,
        debounceDelay: 0
    });

    assert.equal(service.getThemeState().theme, 'sepia');
    assert.equal(service.removeCustomTheme('sepia'), true);
    await new Promise(resolve => setTimeout(resolve, 0));
    assert.equal(service.getThemeState().theme, 'dark');
    assert.deepEqual(service.getThemeState().themes, ['dark']);
});

test('invalid schedules use safe defaults and disabling scheduling removes listeners', () => {
    service.init({
        themes: ['light', 'dark', 'auto'],
        customThemes: [],
        storageKey: 'theme',
        attributeName: 'data-theme',
        enableSystem: true,
        enableColorScheme: false,
        enableScheduling: false,
        scheduleConfig: { lightStart: 'abc', darkStart: '25:00' },
        debounceDelay: 0
    });

    assert.deepEqual(service.getThemeState().scheduleConfig, {
        lightStart: '06:00',
        darkStart: '18:00',
        timezone: 'local'
    });
    service.setSchedule({ lightStart: '06:00', darkStart: '18:00' });
    storage.set('theme', 'auto');
    systemTheme = 'light';
    const currentMinute = new Date().getHours() * 60 + new Date().getMinutes();
    const formatTime = totalMinutes =>
        `${String(Math.floor(totalMinutes / 60) % 24).padStart(2, '0')}:${String(totalMinutes % 60).padStart(2, '0')}`;
    service.setSchedule({
        lightStart: formatTime((currentMinute + 5) % 1440),
        darkStart: formatTime((currentMinute + 10) % 1440)
    });

    service.enableScheduling(true);
    assert.equal(documentListeners.has('visibilitychange'), true);
    assert.equal(attributes.get('data-theme'), 'dark');

    service.enableScheduling(false);
    assert.equal(documentListeners.has('visibilitychange'), false);
    assert.equal(attributes.get('data-theme'), 'light');
});

test('rejected .NET callbacks unsubscribe instead of remaining active', async () => {
    service.init({
        themes: ['light', 'dark', 'auto'],
        customThemes: [],
        storageKey: 'theme',
        attributeName: 'data-theme',
        enableSystem: true,
        enableColorScheme: false,
        debounceDelay: 0
    });

    let callbackCount = 0;
    service.subscribe({
        invokeMethodAsync() {
            callbackCount++;
            return Promise.reject(new Error('disposed .NET reference'));
        }
    });

    await service.setTheme('dark');
    await new Promise(resolve => setTimeout(resolve, 0));
    await service.setTheme('light');
    await new Promise(resolve => setTimeout(resolve, 0));
    assert.equal(callbackCount, 1);
});
