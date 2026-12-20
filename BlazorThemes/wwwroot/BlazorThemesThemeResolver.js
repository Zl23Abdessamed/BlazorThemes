(function (global) {
    const defaultTokens = Object.freeze({
        light: Object.freeze({
            primary: '#2563eb',
            secondary: '#7c3aed',
            accent: '#0891b2',
            background: '#ffffff',
            surface: '#f8fafc',
            foreground: '#0f172a',
            muted: '#64748b',
            border: '#e2e8f0'
        }),
        dark: Object.freeze({
            primary: '#60a5fa',
            secondary: '#a78bfa',
            accent: '#22d3ee',
            background: '#0f172a',
            surface: '#1e293b',
            foreground: '#f8fafc',
            muted: '#94a3b8',
            border: '#334155'
        })
    });

    function resolveTheme(theme, systemTheme, forcedTheme, enableSystem) {
        const selectedTheme = forcedTheme || theme || 'auto';
        if (selectedTheme === 'auto') {
            return enableSystem ? systemTheme : 'light';
        }

        return selectedTheme;
    }

    function applyRootTheme(root, theme, attributeName = 'data-theme', customTokens = {}) {
        root.setAttribute(attributeName, theme);
        root.setAttribute(`${attributeName}-resolved`, theme);
        root.classList.toggle('dark', theme === 'dark');

        const tokens = defaultTokens[theme];
        for (const name of Object.keys(defaultTokens.light)) {
            const value = customTokens[name] ?? tokens?.[name];
            if (value === undefined) {
                root.style.removeProperty(`--bt-color-${name}`);
            } else {
                root.style.setProperty(`--bt-color-${name}`, value);
            }
        }
        root.style.setProperty('--theme-name', theme);
    }

    function initializeFromScript(script) {
        const settings = script.dataset;
        const storageKey = settings.storageKey || 'theme';
        const attributeName = settings.attributeName || 'data-theme';
        const enableSystem = settings.enableSystem !== 'false';
        let themes = ['light', 'dark', 'auto'];

        if (settings.themes) {
            try {
                themes = JSON.parse(settings.themes);
                if (!Array.isArray(themes) || themes.some(theme => typeof theme !== 'string')) {
                    throw new TypeError('The themes setting must be an array of strings.');
                }
            } catch (error) {
                console.error('Invalid BlazorThemes bootstrap themes setting.', error);
                themes = ['light', 'dark', 'auto'];
            }
        }

        const requestedForcedTheme = settings.forcedTheme || null;
        const forcedTheme = themes.includes(requestedForcedTheme) ? requestedForcedTheme : null;
        if (requestedForcedTheme && !forcedTheme) {
            console.warn(`Invalid forced theme in BlazorThemes bootstrap settings: ${requestedForcedTheme}`);
        }
        let storedTheme = null;
        try {
            storedTheme = global.localStorage.getItem(storageKey);
        } catch {
            // Storage can be unavailable in restricted browser contexts.
        }

        const systemTheme = global.matchMedia?.('(prefers-color-scheme: dark)').matches
            ? 'dark'
            : 'light';
        const preferredTheme = requestedForcedTheme
            ? forcedTheme || 'light'
            : storedTheme && themes.includes(storedTheme) && storedTheme !== 'auto'
                ? storedTheme
                : enableSystem ? systemTheme : 'light';
        const selectedTheme = themes.includes(preferredTheme) ? preferredTheme : 'light';
        const resolvedTheme = resolveTheme(selectedTheme, systemTheme, forcedTheme, enableSystem);

        applyRootTheme(document.documentElement, resolvedTheme, attributeName);
    }

    const resolver = Object.freeze({
        resolveTheme,
        applyRootTheme,
        initializeFromScript,
        getTokenNames: () => Object.keys(defaultTokens.light)
    });

    global.BlazorThemesThemeResolver = resolver;

    if (typeof document !== 'undefined' &&
        document.currentScript?.dataset?.blazorThemesBootstrap !== undefined) {
        initializeFromScript(document.currentScript);
    }
})(globalThis);
