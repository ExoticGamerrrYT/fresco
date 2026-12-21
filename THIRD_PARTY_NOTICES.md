# Third-party notices

Fresco does not include or bundle code from other projects. Its app catalog and tweak definitions
were written for Fresco, using the following projects as references for package names, registry
values and techniques. Their notices are reproduced here as credit.

---

## Win11Debloat

- Repository: https://github.com/Raphire/Win11Debloat
- Used for: the list of removable app packages and which ones are recommended by default
  (`Config/Apps.json`), the app removal approach (remove for all users + deprovision), and registry
  values in `Regfiles/` (Copilot, Recall / Click to Do, Bing in Search, lock screen tips).
- License: MIT

```
MIT License

Copyright (c) 2020 Raphire (https://github.com/Raphire)

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

---

## WinUtil (Chris Titus Tech's Windows Utility)

- Repository: https://github.com/ChrisTitusTech/winutil
- Used for: registry values in `config/tweaks.json` (End task on the taskbar, classic context menu,
  Home and Gallery in File Explorer, file extensions, hidden files, taskbar toggles, dark theme,
  Settings home page, Windows AI) and the Explorer restart / setting-change broadcast approach.
- License: MIT

```
MIT License

Copyright (c) 2022 CT Tech Group LLC

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

---

## Winhance

- Repository: https://github.com/memstechtips/Winhance
- Copyright (c) 2025 Marco du Plessis
- Used for (as a reference only, no code copied): Start menu values (all apps view, Recent
  section, account notifications, user information), taskbar values (notification bell, Copilot and
  Recall pins), power setting GUIDs (display, sleep, buttons, lid, energy saver), Alt + Tab filter
  values and Copilot / AI package names.
- License: PolyForm Shield License 1.0.0 — https://polyformproject.org/licenses/shield/1.0.0

---

## Other references

- ElevenForum tutorials (https://www.elevenforum.com/): battery percentage on the taskbar, Resume,
  content adaptive brightness and touchpad accelerated scrolling values.
- Microsoft documentation for the power management API (`powrprof.dll`) and Windows policies.
