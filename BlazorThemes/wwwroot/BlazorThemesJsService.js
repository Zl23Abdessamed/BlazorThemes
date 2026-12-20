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
    static scheduleConfig = {
        lightStart: '06:00',
        darkStart: '18:00',
        timezone: 'local'
    };

    // Internal state
    static _debounceTimer = null;
    static _schedulingTimer = null;
    static _storageHandler = null;
    static _visibilityChangeHandler = null;
    static _themeClass = null;


    static init(options = {}) {
        this.destroy();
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

        const customThemesFromOptions = options.customThemes || [];
        if (options.customThemes) {
            delete options.customThemes;
        }

        Object.assign(this, options);

        if (customThemesFromOptions && Array.isArray(customThemesFromOptions)) {
            customThemesFromOptions.forEach(theme => {
                this.customThemes.add(theme);
            });
        }

        this.customThemes.forEach(theme => {
            if (!this.themes.includes(theme)) {
                this.themes.push(theme);
            }
        });


        // Prevent flash by immediately setting the theme
        this.applyTheme(this.getPreferredTheme(), false);

        // Watch for system theme changes only if system is enabled
        if (this.enableSystem) {
            this.setupSystemThemeWatcher();
        }

        // Sync across tabs
        this.setupStorageSync();

        // Setup color scheme meta tag if enabled
        if (this.enableColorScheme) {
            this.updateColorScheme();
        }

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
        if (!this.enableScheduling || this.forcedTheme || !this.scheduleConfig) return;

        const now = new Date();
        const currentTime = now.getHours() * 60 + now.getMinutes();

        // Parse schedule times
        const lightStart = this.parseTime(this.scheduleConfig.lightStart);
        const darkStart = this.parseTime(this.scheduleConfig.darkStart);

        // Determine if it should be dark theme
        let shouldBeDark;
        if (lightStart < darkStart) {
            shouldBeDark = currentTime >= darkStart || currentTime < lightStart;
        } else {
            shouldBeDark = currentTime >= darkStart && currentTime < lightStart;
        }

        const scheduledTheme = shouldBeDark ? 'dark' : 'light';
        const currentTheme = this.getStoredTheme();

        if (!currentTheme || currentTheme === 'auto') {
            if (this.getResolvedTheme() !== scheduledTheme) {
                this.applyTheme(scheduledTheme, false);
            }
        }
    }

    static parseTime(timeStr) {
        const [hours, minutes] = timeStr.split(':').map(Number);
        return hours * 60 + minutes;
    }

    static setupSystemThemeWatcher() {
        const mediaQuery = window.matchMedia('(prefers-color-scheme: dark)');
        const handler = (e) => {
            this.debouncedThemeUpdate(() => {
                const currentTheme = this.getStoredTheme();
                if (!currentTheme || currentTheme === 'auto') {
                    this.applyTheme(this.getPreferredTheme());
                }
                this.notifySystemThemeChange(e.matches ? 'dark' : 'light');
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
                this.debouncedThemeUpdate(() => {
                    const newTheme = event.newValue || this.getSystemTheme();
                    this.applyTheme(newTheme, false);
                });
            }
        };
        window.addEventListener('storage', this._storageHandler);
    }

    static debouncedThemeUpdate(callback) {
        if (this._debounceTimer) {
            clearTimeout(this._debounceTimer);
        }

        this._debounceTimer = setTimeout(() => {
            callback();
            this._debounceTimer = null;
        }, this.debounceDelay);
    }

    static getPreferredTheme() {
        if (this.forcedTheme) return this.forcedTheme;

        const storedTheme = this.getStoredTheme();
        if (storedTheme && storedTheme !== 'auto') return storedTheme;

        return globalThis.BlazorThemesThemeResolver.resolveTheme(
            'auto',
            this.getSystemTheme(),
            null,
            this.enableSystem);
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

    static getSystemTheme() {
        return window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
    }

    static applyTheme(theme, persist = true) {
        // Handle forced theme
        if (this.forcedTheme) {
            theme = this.forcedTheme;
            persist = false;
        }

        // Validate theme
        if (!this.themes.includes(theme)) {
            theme = 'light';
        }

        const resolvedTheme = globalThis.BlazorThemesThemeResolver.resolveTheme(
            theme,
            this.getSystemTheme(),
            null,
            this.enableSystem);

        // Store the selected theme (not resolved)
        if (persist) {
            this.persistTheme(theme);
        }

        // Update color scheme
        if (this.enableColorScheme) {
            this.updateColorScheme(resolvedTheme);
        }

        // Apply custom CSS properties
        this.applyThemeVariables(resolvedTheme);

        // Notify observers
        this.notifyObservers();
    }

    static persistTheme(theme) {
        try {
            if (theme === this.getSystemTheme() && this.enableSystem) {
                localStorage.removeItem(this.storageKey);
            } else {
                localStorage.setItem(this.storageKey, theme);
            }
        } catch (error) {
            console.warn('Theme persistence failed:', error);
        }
    }

    static updateColorScheme(theme = null) {
        const resolvedTheme = theme || this.getResolvedTheme();
        let metaTag = document.querySelector('meta[name="color-scheme"]');

        if (!metaTag) {
            metaTag = document.createElement('meta');
            metaTag.name = 'color-scheme';
            document.head.appendChild(metaTag);
        }

        metaTag.content = resolvedTheme === 'dark' ? 'dark light' : 'light dark';
    }

    static applyThemeVariables(theme) {
        const root = document.documentElement;
        if (this._themeClass) {
            root.classList.remove(this._themeClass);
        }

        this._themeClass = `theme-${theme}`;
        root.classList.add(this._themeClass);

        globalThis.BlazorThemesThemeResolver.applyRootTheme(
            root,
            theme,
            this.attributeName,
            this.customThemeVariables.get(theme));
    }

    static getTheme() {
        return this.getStoredTheme() || 'auto';
    }

    static getResolvedTheme() {
        return document.documentElement.getAttribute(`${this.attributeName}-resolved`) || 'light';
    }

    static setTheme(theme) {
        this.debouncedThemeUpdate(() => {
            this.applyTheme(theme, true);
        });
    }

    static addCustomTheme(themeName, themeConfig = {}) {
        if (!this.themes.includes(themeName)) {
            this.themes.push(themeName);
            this.customThemes.add(themeName);
            this.customThemeVariables.set(themeName, {});

            // Apply theme configuration if provided
            if (Object.keys(themeConfig).length > 0) {
                this.applyCustomThemeConfig(themeName, themeConfig);
            }

            return true;
        }
        return false;
    }

    static removeCustomTheme(themeName) {
        if (this.customThemes.has(themeName)) {
            this.themes = this.themes.filter(t => t !== themeName);
            this.customThemes.delete(themeName);
            this.customThemeVariables.delete(themeName);
            this.customThemeStyles.get(themeName)?.remove();
            this.customThemeStyles.delete(themeName);

            // Switch to default theme if current theme is being removed
            if (this.getTheme() === themeName) {
                this.setTheme('light');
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
        this.scheduleConfig = { ...this.scheduleConfig, ...config };
        if (this.enableScheduling) {
            this.updateScheduledTheme();
        }
    }

    static enableThemeScheduling(enable = true) {
        this.enableScheduling = enable;

        if (enable) {
            this.setupThemeScheduling();
        } else if (this._schedulingTimer) {
            clearInterval(this._schedulingTimer);
            this._schedulingTimer = null;
        }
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
        const currentState = {
            theme: this.getTheme(),
            resolvedTheme: this.getResolvedTheme(),
            systemTheme: this.getSystemTheme(),
            themes: [...this.themes],
            forcedTheme: this.forcedTheme,
            schedulingEnabled: this.enableScheduling,
            scheduleConfig: { ...this.scheduleConfig }
        };

        this.observers.forEach(callback => {
            try {
                callback(currentState);
            } catch (error) {
                console.error('Theme observer error:', error);
            }
        });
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
        this.forcedTheme = theme;
        if (theme) {
            this.applyTheme(theme, false);
        } else {
            this.applyTheme(this.getPreferredTheme());
        }
    }

    static clearForcedTheme() {
        this.forceTheme(null);
    }

    static getThemeState() {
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

    static destroy() {
        // Clear timers
        if (this._debounceTimer) {
            clearTimeout(this._debounceTimer);
            this._debounceTimer = null;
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
    ThemeManager.setTheme(theme);
    return ThemeManager.getThemeState();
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
    ThemeManager.forceTheme(theme);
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
        dotNetHelper.invokeMethodAsync(methodName, state);
    });

    return {
        dispose: unsubscribe
    };
}

export function subscribeToSystemTheme(dotNetHelper, methodName = 'OnSystemThemeChanged') {
    const unsubscribe = ThemeManager.subscribeToSystemTheme((systemTheme) => {
        dotNetHelper.invokeMethodAsync(methodName, systemTheme);
    });

    return {
        dispose: unsubscribe
    };
}

export function destroy() {
    ThemeManager.destroy();
}