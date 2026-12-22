import './BlazorThemesThemeResolver.js';

class ThemeManager {
    static themes = ['light', 'dark', 'auto']; // Extensible theme list
    static storageKey = 'theme';
    static attributeName = 'data-theme';
    static enableSystem = true;
    static enableColorScheme = true;
    static forcedTheme = null;
    static nonce = null;
    static customThemes = new Set();
    static customThemeVariables = new Map();
    static customThemeStyles = new Map();
    static observers = new Set();
    static colorSchemeChangeListeners = new Set();

    static debounceDelay = 150;
    static enableScheduling = false;
    static selectedTheme = 'auto';
    static resolvedTheme = 'light';
    static _lastNotifiedState = null;
    static scheduleConfig = {
        lightStart: '06:00',
        darkStart: '18:00',
        timezone: 'local'
    };

    // Internal state
    static _systemDebounceTimer = null;
    static _storageDebounceTimer = null;
    static _schedulingTimer = null;
    static _storageHandler = null;
    static _visibilityChangeHandler = null;


    static init(options = {}) {
        this.destroy();
        this._lastNotifiedState = null;
        this.themes = ['light', 'dark', 'auto'];
        this.customThemes.clear();
        this.customThemeVariables.clear();
        this.customThemeStyles.clear();
        this.storageKey = 'theme';
        this.attributeName = 'data-theme';
        this.enableSystem = true;
        this.enableColorScheme = true;
        this.forcedTheme = null;
        this.nonce = null;
        this.debounceDelay = 150;
        this.enableScheduling = false;
        this.scheduleConfig = {
            lightStart: '06:00',
            darkStart: '18:00',
            timezone: 'local'
        };

        if (!options || typeof options !== 'object' || Array.isArray(options)) {
            options = {};
        }

        const defaultThemes = ['light', 'dark', 'auto'];
        const requestedThemes = Array.isArray(options.themes) ? options.themes : defaultThemes;
        const normalizedThemes = [...new Set(requestedThemes.filter(
            theme => typeof theme === 'string' && theme.trim().length > 0
        ))];
        this.themes = normalizedThemes.length > 0 ? normalizedThemes : defaultThemes;

        if (typeof options.storageKey === 'string') this.storageKey = options.storageKey;
        if (typeof options.attributeName === 'string') this.attributeName = options.attributeName;
        if (typeof options.enableSystem === 'boolean') this.enableSystem = options.enableSystem;
        if (typeof options.enableColorScheme === 'boolean') this.enableColorScheme = options.enableColorScheme;
        if (typeof options.nonce === 'string' || options.nonce === null) this.nonce = options.nonce;
        if (Number.isFinite(options.debounceDelay) && options.debounceDelay >= 0) {
            this.debounceDelay = options.debounceDelay;
        }
        if (typeof options.enableScheduling === 'boolean') this.enableScheduling = options.enableScheduling;

        const suppliedSchedule = options.scheduleConfig;
        if (suppliedSchedule && typeof suppliedSchedule === 'object' && !Array.isArray(suppliedSchedule)) {
            const lightStart = this.parseTime(suppliedSchedule.lightStart);
            const darkStart = this.parseTime(suppliedSchedule.darkStart);
            this.scheduleConfig = {
                lightStart: lightStart === null ? this.scheduleConfig.lightStart : suppliedSchedule.lightStart,
                darkStart: darkStart === null ? this.scheduleConfig.darkStart : suppliedSchedule.darkStart,
                timezone: typeof suppliedSchedule.timezone === 'string'
                    ? suppliedSchedule.timezone
                    : this.scheduleConfig.timezone
            };
        }

        const customThemesFromOptions = Array.isArray(options.customThemes)
            ? [...new Set(options.customThemes.filter(
                theme => typeof theme === 'string' && theme.trim().length > 0
            ))]
            : [];
        customThemesFromOptions.forEach(theme => this.customThemes.add(theme));

        this.customThemes.forEach(theme => {
            if (!this.themes.includes(theme)) {
                this.themes.push(theme);
            }
        });

        this.forcedTheme = typeof options.forcedTheme === 'string' &&
            this.themes.includes(options.forcedTheme)
            ? options.forcedTheme
            : null;

        // Prevent flash by immediately setting the theme
        this.selectedTheme = this.getStoredTheme() || this.getDefaultTheme();
        this.applyTheme(this.selectedTheme, false);

        // Watch for system theme changes only if system is enabled
        if (this.enableSystem) {
            this.setupSystemThemeWatcher();
        }

        // Sync across tabs
        this.setupStorageSync();

        // Setup theme scheduling if enabled
        if (this.enableScheduling) {
            this.setupThemeScheduling();
        }

        // Notify initial state
        this.notifyObservers();
    }

    static setupThemeScheduling() {
        this.updateScheduledTheme();

        // Check every minute for theme updates
        if (!this._schedulingTimer) {
            this._schedulingTimer = setInterval(() => {
                this.updateScheduledTheme();
            }, 60000);
        }

        // Also check when page becomes visible
        if (this._visibilityChangeHandler) {
            document.removeEventListener('visibilitychange', this._visibilityChangeHandler);
        }
        this._visibilityChangeHandler = () => {
            if (!document.hidden) {
                this.updateScheduledTheme();
            }
        };
        document.addEventListener('visibilitychange', this._visibilityChangeHandler);
    }

    static updateScheduledTheme() {
        if (!this.enableScheduling || this.forcedTheme || !this.scheduleConfig ||
            this.selectedTheme !== 'auto') return;

        const now = new Date();
        const currentTime = now.getHours() * 60 + now.getMinutes();

        // Parse schedule times
        const lightStart = this.parseTime(this.scheduleConfig.lightStart);
        const darkStart = this.parseTime(this.scheduleConfig.darkStart);
        if (lightStart === null || darkStart === null) return;

        // Determine if it should be dark theme
        let shouldBeDark;
        if (lightStart < darkStart) {
            shouldBeDark = currentTime >= darkStart || currentTime < lightStart;
        } else {
            shouldBeDark = currentTime >= darkStart && currentTime < lightStart;
        }

        const scheduledTheme = shouldBeDark ? 'dark' : 'light';
        if (this.getResolvedTheme() !== scheduledTheme) {
            this.applyResolvedTheme(scheduledTheme);
        }
    }

    static parseTime(timeStr) {
        if (typeof timeStr !== 'string' ||
            !/^(?:[0-9]|[01][0-9]|2[0-3]):[0-5][0-9]$/.test(timeStr)) {
            return null;
        }

        const [hours, minutes] = timeStr.split(':').map(Number);
        return hours * 60 + minutes;
    }

    static setupSystemThemeWatcher() {
        const mediaQuery = window.matchMedia('(prefers-color-scheme: dark)');
        const handler = (e) => {
            this.debouncedThemeUpdate('system', () => {
                if (this.selectedTheme === 'auto' && !this.enableScheduling) {
                    this.applyTheme(this.selectedTheme, false);
                }
                this.notifySystemThemeChange(e.matches ? 'dark' : 'light');
                this.notifyObservers();
            });
        };

        if (this._systemThemeHandler && this._systemMediaQuery) {
            this._systemMediaQuery.removeEventListener('change', this._systemThemeHandler);
        }
        mediaQuery.addEventListener('change', handler);

        // Store reference for cleanup
        this._systemThemeHandler = handler;
        this._systemMediaQuery = mediaQuery;
    }

    static setupStorageSync() {
        if (this._storageHandler) {
            window.removeEventListener('storage', this._storageHandler);
        }
        this._storageHandler = (event) => {
            if (event.key === this.storageKey) {
                this.debouncedThemeUpdate('storage', () => {
                    const newTheme = event.newValue === null
                        ? this.getDefaultTheme()
                        : event.newValue;
                    if (this.themes.includes(newTheme)) {
                        this.applyTheme(newTheme, false);
                    }
                });
            }
        };
        window.addEventListener('storage', this._storageHandler);
    }

    static debouncedThemeUpdate(source, callback) {
        const timerProperty = source === 'system' ? '_systemDebounceTimer' : '_storageDebounceTimer';
        if (this[timerProperty]) {
            clearTimeout(this[timerProperty]);
        }

        this[timerProperty] = setTimeout(() => {
            this[timerProperty] = null;
            callback();
        }, this.debounceDelay);
    }

    static getPreferredTheme() {
        return this.forcedTheme || this.selectedTheme;
    }

    static getStoredTheme() {
        try {
            // Return only if value is valid
            const theme = localStorage.getItem(this.storageKey);
            return this.themes.includes(theme) ? theme : null;
        } catch {
            return null;
        }
    }

    static getDefaultTheme() {
        return this.themes.includes('auto') ? 'auto' : this.themes[0] || 'auto';
    }

    static getSystemTheme() {
        return window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
    }

    static applyTheme(theme, persist = true) {
        if (!this.themes.includes(theme)) return false;

        if (!this.forcedTheme) {
            this.selectedTheme = theme;
            if (persist) {
                this.persistTheme(theme);
            }
        }

        const resolvedTheme = globalThis.BlazorThemesThemeResolver.resolveTheme(
            this.forcedTheme || this.selectedTheme,
            this.getSystemTheme(),
            this.forcedTheme,
            this.enableSystem);

        return this.applyResolvedTheme(resolvedTheme);
    }

    static applyResolvedTheme(theme) {
        this.resolvedTheme = theme;

        if (this.enableColorScheme) {
            this.updateColorScheme(theme);
        }

        this.applyThemeVariables(theme);
        this.notifyObservers();
        return true;
    }

    static persistTheme(theme) {
        try {
            localStorage.setItem(this.storageKey, theme);
        } catch (error) {
            console.warn('Theme persistence failed:', error);
        }
    }

    static updateColorScheme(theme = null) {
        const resolvedTheme = theme || this.getResolvedTheme();
        globalThis.BlazorThemesThemeResolver.applyColorScheme(
            document.documentElement,
            resolvedTheme);
    }

    static applyThemeVariables(theme) {
        globalThis.BlazorThemesThemeResolver.applyRootTheme(
            document.documentElement,
            theme,
            this.attributeName,
            this.customThemeVariables.get(theme));
    }

    static getTheme() {
        return this.selectedTheme;
    }

    static getResolvedTheme() {
        return this.resolvedTheme;
    }

    static setTheme(theme) {
        if (!this.themes.includes(theme)) return Promise.resolve(null);
        return Promise.resolve(this.applyTheme(theme, true) ? this.getThemeState() : null);
    }

    static addCustomTheme(themeName, themeConfig = {}) {
        if (this.themes.includes(themeName) && !this.customThemes.has(themeName)) {
            return false;
        }

        const isNewTheme = !this.customThemes.has(themeName);
        if (isNewTheme) {
            this.themes.push(themeName);
            this.customThemes.add(themeName);
        }

        this.applyCustomThemeConfig(themeName, themeConfig);

        if (isNewTheme && !this.forcedTheme && this.getStoredTheme() === themeName) {
            return this.applyTheme(themeName, false);
        }

        if (!isNewTheme &&
            (this.selectedTheme === themeName || this.resolvedTheme === themeName)) {
            return this.applyTheme(this.selectedTheme, false);
        }

        this.notifyObservers();
        return true;
    }

    static removeCustomTheme(themeName) {
        if (this.customThemes.has(themeName)) {
            const wasActive = this.selectedTheme === themeName || this.resolvedTheme === themeName;
            this.themes = this.themes.filter(t => t !== themeName);
            this.customThemes.delete(themeName);
            this.customThemeVariables.delete(themeName);
            this.customThemeStyles.get(themeName)?.remove();
            this.customThemeStyles.delete(themeName);

            // Switch to default theme if current theme is being removed
            if (wasActive) {
                const fallbackTheme = this.themes.find(theme => theme !== 'auto') || this.themes[0];
                if (fallbackTheme) {
                    this.setTheme(fallbackTheme);
                } else {
                    this.selectedTheme = 'auto';
                    this.persistTheme('auto');
                    this.applyResolvedTheme('light');
                }
            } else {
                this.notifyObservers();
            }

            return true;
        }
        return false;
    }

    static applyCustomThemeConfig(themeName, config) {
        this.customThemeStyles.get(themeName)?.remove();

        const style = document.createElement('style');
        let css = `[${this.attributeName}="${themeName}"] {\n`;

        Object.entries(config).forEach(([key, value]) => {
            const propertyName = key.startsWith('--') ? key : `--${key}`;
            css += `  ${propertyName}: ${value};\n`;
        });

        css += '}\n';
        style.textContent = css;

        if (this.nonce) style.nonce = this.nonce;
        document.head.appendChild(style);
        this.customThemeStyles.set(themeName, style);

        const tokenValues = {};
        for (const [key, value] of Object.entries(config)) {
            const tokenName = key.replace(/^(?:--)?bt-color-/, '');
            if (tokenName !== key &&
                globalThis.BlazorThemesThemeResolver.getTokenNames().includes(tokenName)) {
                tokenValues[tokenName] = value;
            }
        }
        this.customThemeVariables.set(themeName, tokenValues);
    }

    static setSchedule(config) {
        const lightStart = this.parseTime(config?.lightStart);
        const darkStart = this.parseTime(config?.darkStart);
        this.scheduleConfig = {
            ...this.scheduleConfig,
            ...(lightStart === null ? {} : { lightStart: config.lightStart }),
            ...(darkStart === null ? {} : { darkStart: config.darkStart }),
            ...(typeof config?.timezone === 'string' ? { timezone: config.timezone } : {})
        };
        if (this.enableScheduling) {
            this.updateScheduledTheme();
        }
        this.notifyObservers();
    }

    static enableThemeScheduling(enable = true) {
        const wasEnabled = this.enableScheduling;
        this.enableScheduling = Boolean(enable);

        if (this.enableScheduling) {
            this.setupThemeScheduling();
        } else {
            if (this._schedulingTimer) {
                clearInterval(this._schedulingTimer);
                this._schedulingTimer = null;
            }
            if (this._visibilityChangeHandler) {
                document.removeEventListener('visibilitychange', this._visibilityChangeHandler);
                this._visibilityChangeHandler = null;
            }

            if (wasEnabled) {
                this.applyTheme(this.selectedTheme, false);
            }
        }

        this.notifyObservers();
    }

    static subscribe(callback) {
        this.observers.add(callback);
        return () => this.observers.delete(callback);
    }

    static subscribeToSystemTheme(callback) {
        this.colorSchemeChangeListeners.add(callback);
        return () => this.colorSchemeChangeListeners.delete(callback);
    }

    static notifyObservers() {
        const currentState = this.buildState();
        const stateSignature = JSON.stringify(currentState);
        if (stateSignature === this._lastNotifiedState) return;
        this._lastNotifiedState = stateSignature;

        this.observers.forEach(callback => {
            try {
                callback(currentState);
            } catch (error) {
                console.error('Theme observer error:', error);
            }
        });
    }

    static buildState() {
        return {
            theme: this.getTheme(),
            resolvedTheme: this.getResolvedTheme(),
            systemTheme: this.getSystemTheme(),
            themes: [...this.themes],
            forcedTheme: this.forcedTheme,
            enableSystem: this.enableSystem,
            customThemes: [...this.customThemes],
            schedulingEnabled: this.enableScheduling,
            scheduleConfig: { ...this.scheduleConfig }
        };
    }

    static notifySystemThemeChange(systemTheme) {
        this.colorSchemeChangeListeners.forEach(callback => {
            try {
                callback(systemTheme);
            } catch (error) {
                console.error('System theme observer error:', error);
            }
        });
    }

    static forceTheme(theme) {
        if (theme !== null && !this.themes.includes(theme)) return false;

        this.forcedTheme = theme;
        return this.applyTheme(this.selectedTheme, false);
    }

    static clearForcedTheme() {
        this.forceTheme(null);
    }

    static getThemeState() {
        return this.buildState();
    }

    static destroy() {
        // Clear timers
        for (const timerProperty of ['_systemDebounceTimer', '_storageDebounceTimer']) {
            if (this[timerProperty]) {
                clearTimeout(this[timerProperty]);
                this[timerProperty] = null;
            }
        }

        if (this._schedulingTimer) {
            clearInterval(this._schedulingTimer);
            this._schedulingTimer = null;
        }

        // Clean up event listeners
        if (this._storageHandler) {
            window.removeEventListener('storage', this._storageHandler);
            this._storageHandler = null;
        }
        if (this._visibilityChangeHandler) {
            document.removeEventListener('visibilitychange', this._visibilityChangeHandler);
            this._visibilityChangeHandler = null;
        }
        if (this._systemThemeHandler && this._systemMediaQuery) {
            this._systemMediaQuery.removeEventListener('change', this._systemThemeHandler);
            this._systemThemeHandler = null;
            this._systemMediaQuery = null;
        }

        this.customThemeStyles.forEach(style => style.remove());
        this.customThemeStyles.clear();

        // Clear observers
        this.observers.clear();
        this.colorSchemeChangeListeners.clear();

    }
}

// ES6 Export Functions for Blazor Integration
export function init(options) {
    ThemeManager.init(options);
    return ThemeManager.getThemeState();
}

export function setTheme(theme) {
    return ThemeManager.setTheme(theme);
}

export function getTheme() {
    return ThemeManager.getTheme();
}

export function getResolvedTheme() {
    return ThemeManager.getResolvedTheme();
}

export function getSystemTheme() {
    return ThemeManager.getSystemTheme();
}

export function getAvailableThemes() {
    return ThemeManager.themes;
}

export function getThemeState() {
    return ThemeManager.getThemeState();
}

export function addCustomTheme(name, config) {
    return ThemeManager.addCustomTheme(name, config);
}

export function removeCustomTheme(name) {
    return ThemeManager.removeCustomTheme(name);
}

export function forceTheme(theme) {
    if (!ThemeManager.forceTheme(theme)) return null;
    return ThemeManager.getThemeState();
}

export function clearForcedTheme() {
    ThemeManager.clearForcedTheme();
    return ThemeManager.getThemeState();
}

export function setSchedule(config) {
    ThemeManager.setSchedule(config);
    return ThemeManager.getThemeState();
}

export function enableScheduling(enable) {
    ThemeManager.enableThemeScheduling(enable);
    return ThemeManager.getThemeState();
}

export function subscribe(dotNetHelper, methodName = 'OnThemeChanged') {
    const unsubscribe = ThemeManager.subscribe((state) => {
        dotNetHelper.invokeMethodAsync(methodName, state).catch(() => unsubscribe());
    });

    return {
        dispose: unsubscribe
    };
}

export function subscribeToSystemTheme(dotNetHelper, methodName = 'OnSystemThemeChanged') {
    const unsubscribe = ThemeManager.subscribeToSystemTheme((systemTheme) => {
        dotNetHelper.invokeMethodAsync(methodName, systemTheme).catch(() => unsubscribe());
    });

    return {
        dispose: unsubscribe
    };
}

export function destroy() {
    ThemeManager.destroy();
}