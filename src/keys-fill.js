// Hallow Browser 1.23 - filling 2FA codes, cards and contact info from Hallow Keys (the same field rules as the Hallow Keys extension).
// The browser runs this ONLY in a tab's top frame, ONLY after you picked something in its own key menu (or, for a 2FA code, right
// after you filled a login that has one, on the next page of the same site within 2 minutes). Each run is a fresh copy with the
// values for that one call; nothing stays in the page. HK_ORIGIN / HK_ACTION / HK_DATA are put in by the browser.
// 1.24: "qr" - where the top page's square pictures are and its own canvases / same-origin images, for "Scan QR code on this page"
// (only after that click; Hallow Keys reads the codes); the probe's "qr" says a 2FA setup page shows a QR-looking picture.
// 1.26: "watch" - tells the browser which kind of box you clicked into and where (no values), so it can open its own suggestion
// list over the page; "login" / "gen" - the fill after you picked a login or "Use a strong password" in that list.
// 1.30: "otpwatch" - tells the browser when a 2FA code box appears in a page that changes without loading (a sign-in that shows its
// 2FA step in place, like a NAS's web UI) - no values, at most once a second; 2FA boxes as the Hallow Keys 2.32 extension finds them
// (split boxes without maxlength, "security code" / "6-digit code" boxes, a 2FA box of type password is not a password box).
(function (HK_ORIGIN, HK_ACTION, HK_DATA) {
  'use strict';
  try {
    if (window.top !== window || location.origin !== HK_ORIGIN) return JSON.stringify({ r: 'origin' });
    const secure = location.protocol === 'https:';
    // 1.28.5: "visible" also rules out the ways sign-in pages hide helper boxes (Google keeps the account in a hidden "identifier" box, and
    // a hidden password box for other password managers): aria-hidden on the box (or on its parent for a box taken out of the tab order),
    // moved off the page's left / top edge, clipped to nothing - and it looks up through open shadow roots
    const up = e => e.parentElement || (e.parentNode && e.parentNode.host) || null;
    function clippedAway(s) {
      if (s.position !== 'absolute' && s.position !== 'fixed') return false;
      const m = /^rect\(\s*([-\d.]+)px,?\s*([-\d.]+)px,?\s*([-\d.]+)px,?\s*([-\d.]+)px\s*\)$/.exec(s.clip || '');
      if (m && (parseFloat(m[2]) - parseFloat(m[4]) <= 1 || parseFloat(m[3]) - parseFloat(m[1]) <= 1)) return true;
      return /inset\(\s*(4[5-9]|50|100)%/.test(s.clipPath || '');
    }
    function visible(el) {
      if (!el || el.disabled || el.readOnly) return false;
      if (el.type === 'hidden') return false;
      const r = el.getBoundingClientRect(); if (r.width < 4 || r.height < 4) return false;
      if (r.right + window.scrollX <= 0 || r.bottom + window.scrollY <= 0) return false;
      if (el.getAttribute('aria-hidden') === 'true') return false;
      const outOfTabs = el.getAttribute('tabindex') === '-1';
      for (let e = el; e && e.nodeType === 1; e = up(e)) {
        if (outOfTabs && e !== el && e.getAttribute('aria-hidden') === 'true') return false;
        const s = getComputedStyle(e);
        if (s.display === 'none' || s.visibility === 'hidden' || s.visibility === 'collapse' || parseFloat(s.opacity) < 0.1) return false;
        if (clippedAway(s)) return false;
      }
      return true;
    }
    // 1.28.5: boxes inside open shadow roots too (pages built from web components), and the box that really has the focus in one
    function shadowAll(sel) {
      const out = []; let seen = 0;
      const walk = root => { for (const el of root.querySelectorAll('*')) { if (++seen > 20000) return; if (el.shadowRoot) { out.push(...el.shadowRoot.querySelectorAll(sel)); walk(el.shadowRoot); } } };
      try { walk(document); } catch (e) { }
      return out;
    }
    function deepActive() { let a = document.activeElement; while (a && a.shadowRoot && a.shadowRoot.activeElement) a = a.shadowRoot.activeElement; return a; }
    const scopeOf = el => el.form ? [...el.form.querySelectorAll('input')] : [...el.getRootNode().querySelectorAll('input')];
    const typeOf = c => (c.getAttribute('type') || '').toLowerCase();
    const userTypes = ['text', 'email', 'tel', ''];
    function labelText(el) {
      let t = '';
      try { if (el.id) { const l = document.querySelector('label[for="' + CSS.escape(el.id) + '"]'); if (l) t += ' ' + l.textContent; } } catch (e) { }
      const p = el.closest && el.closest('label'); if (p) t += ' ' + p.textContent;
      const lb = el.getAttribute('aria-labelledby'); if (lb) lb.split(/\s+/).forEach(id => { const x = document.getElementById(id); if (x) t += ' ' + x.textContent; });
      return t;
    }
    function desc(el) { return [el.getAttribute('name'), el.id, el.getAttribute('placeholder'), el.getAttribute('aria-label'), el.getAttribute('data-testid'), labelText(el)].join(' ').toLowerCase().replace(/\s+/g, ' '); }
    function ac(el) { return (el.getAttribute('autocomplete') || '').toLowerCase().split(/\s+/).filter(t => t && !/^section-/.test(t) && !['shipping', 'billing', 'home', 'work', 'mobile', 'fax', 'pager', 'on'].includes(t)); }
    const pwBox = p => visible(p) && p.maxLength !== 1 && !looksOtp(p);   // 1.30: a 2FA box of type password isn't a password box
    const passwords = () => { const l = [...document.querySelectorAll('input[type=password]')].filter(pwBox); return l.length ? l : shadowAll('input[type=password]').filter(pwBox); };
    function loginUsers() {
      const set = new Set();
      for (const p of passwords()) {
        const scope = scopeOf(p); const i = scope.indexOf(p);
        for (let j = i - 1; j >= 0; j--) { const c = scope[j]; if (userTypes.includes(typeOf(c)) && visible(c) && !cardField(c) && !looksOtp(c)) { set.add(c); break; } if (c.type === 'password') break; }
        set.add(p);
      }
      return set;
    }
    // ---- 2FA code boxes
    // 1.30: as the Hallow Keys 2.32 extension - "security code" is a card's only next to a card number; "login_code" is never a username
    const notOtpRe = /captcha|promo|coupon|voucher|gift|zip|post.?code|postal|referr|invite|discount|country|area|phone|tel(ephone)?\b|card|cvc|cvv|search/i;
    const numericish = i => /numeric|decimal/.test((i.getAttribute('inputmode') || '').toLowerCase()) || ['tel', 'number'].includes(typeOf(i)) || /\\d|\[0-9\]/.test(i.getAttribute('pattern') || '');
    function looksOtp(i) {
      if (!i || i.tagName !== 'INPUT') return false;
      if (ac(i).includes('one-time-code')) return true;
      const d = [i.name, i.id, i.placeholder, i.getAttribute('aria-label') || '', i.getAttribute('autocomplete') || '', i.getAttribute('data-testid') || ''].join(' ');
      if (notOtpRe.test(d)) return false;
      if (/one.?time|\botp|totp|2fa|mfa|two.?factor|verification.?code|verify.?code|auth\w*.?code|passcode|login.?code|security.?code|digit.?code/i.test(d)) return true;
      return /\bcode\b|token|verif/i.test(d) && (numericish(i) || (i.maxLength >= 4 && i.maxLength <= 8));
    }
    const smallBox = i => { const r = i.getBoundingClientRect(); return r.width > 0 && r.width <= 72; };
    function otpFields() {
      const login = loginUsers();
      const cards = [...document.querySelectorAll('input')].some(x => visible(x) && cardField(x) === 'number');
      const vis = [...document.querySelectorAll('input')].filter(i => ['text', 'tel', 'number', 'password', ''].includes(typeOf(i)) && !login.has(i) && !(cards && cardField(i)) && visible(i));
      const one = vis.find(i => ac(i).includes('one-time-code') && i.maxLength !== 1 && !smallBox(i) && typeOf(i) !== 'password');
      if (one) return [one];
      const groups = new Map();   // split boxes: 4-8 single-digit boxes side by side (maxlength 1, or small boxes in a row)
      for (const i of vis.filter(x => x.maxLength === 1 || (x.maxLength < 0 || x.maxLength > 1) && smallBox(x) && (numericish(x) || looksOtp(x)))) {
        const k = i.parentElement && [...i.parentElement.children].filter(c => c.tagName === 'INPUT').length >= 4 ? i.parentElement : (i.parentElement && i.parentElement.parentElement) || i.form || document.body;
        if (!groups.has(k)) groups.set(k, []); groups.get(k).push(i);
      }
      for (const g of groups.values()) if (g.length >= 4 && g.length <= 8) return g;
      const named = vis.find(i => i.maxLength !== 1 && typeOf(i) !== 'password' && looksOtp(i));
      return named ? [named] : [];
    }
    // ---- cards
    const rx = {
      cvc: /\b(cvc2?|cvv2?|csc|cid|cvn)\b|security.?(code|number)|card.?(code|verification)|verification.?(value|number)/,
      number: /card.?(number|no\b|num)|\bcc.?(number|num|no)\b|ccnum|cardnumber|credit.?card.?(number|no)?$|kartennummer|num[eé]ro.?(de.?)?carte|\bpan\b/,
      name: /card.?holder|name.?on.?(the.?)?card|\bcc.?name|holder.?name|card.?name|cardholder|nombre.?(del.?)?titular/,
      month: /exp\w*.?(month|mon|mm)\b|(card|cc).?(month|mm)\b|exp.?m\b|\bmm\b|\bmonth\b/,
      year: /exp\w*.?(year|yr|yy)|(card|cc).?(year|yy)|exp.?y\b|\byy(yy)?\b|\byear\b/,
      exp: /expir|exp.?date|\bexp\b|mm.?\/?.?yy|valid.?(thru|through|until|to)|cc.?exp|card.?exp|ablauf/
    };
    function looksMonthSelect(el) { if (el.tagName !== 'SELECT') return false; const o = [...el.options].map(x => (x.value + ' ' + x.text).toLowerCase()); return o.length >= 12 && o.length <= 14 && o.filter(t => /\b(0?[1-9]|1[0-2])\b|jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec/.test(t)).length >= 12; }
    function looksYearSelect(el) { if (el.tagName !== 'SELECT') return false; const y = new Date().getFullYear(); return [...el.options].filter(x => { const n = parseInt(x.value || x.text, 10); return (n >= y - 1 && n <= y + 25) || (n >= (y % 100) - 1 && n <= (y % 100) + 25 && /^\d{2}$/.test((x.value || x.text).trim())); }).length >= 4; }
    function cardField(el) {
      if (!el || !el.tagName) return null;
      const t = typeOf(el); if (el.tagName === 'INPUT' && !['text', 'tel', 'number', 'password', ''].includes(t)) return null;
      const a = ac(el);
      if (a.includes('cc-number')) return 'number'; if (a.includes('cc-csc')) return 'cvc'; if (a.includes('cc-exp')) return 'exp';
      if (a.includes('cc-exp-month')) return 'month'; if (a.includes('cc-exp-year')) return 'year';
      if (a.includes('cc-name') || a.includes('cc-given-name') || a.includes('cc-family-name')) return 'name';
      if (a.some(x => ['username', 'current-password', 'new-password', 'email', 'one-time-code', 'name', 'given-name', 'family-name', 'tel', 'postal-code'].includes(x))) return null;
      const d = desc(el); if (!d.trim()) return null;
      if (rx.cvc.test(d)) return 'cvc';
      if (rx.number.test(d)) return 'number';
      if (rx.name.test(d)) return 'name';
      if (/(exp|valid|card|cc)/.test(d) || el.tagName === 'SELECT') {
        if (rx.month.test(d) && !rx.year.test(d)) return 'month';
        if (rx.year.test(d) && !rx.month.test(d)) return 'year';
      }
      if (rx.exp.test(d)) return 'exp';
      if (looksMonthSelect(el) && /exp|card|cc|month/.test(d)) return 'month';
      if (looksYearSelect(el) && /exp|card|cc|year/.test(d)) return 'year';
      return null;
    }
    function cardForm() {
      const nums = [...document.querySelectorAll('input')].filter(i => visible(i) && cardField(i) === 'number');
      if (!nums.length) return null;
      const all = [...(nums[0].form || document).querySelectorAll('input,select')].filter(visible);
      const f = { number: [], name: [], exp: [], month: [], year: [], cvc: [] };
      for (const el of all) { const k = cardField(el); if (k) f[k].push(el); }
      return f.number.length ? f : null;
    }
    // ---- contact info (addresses / identities)
    const idRx = [
      ['email', /e.?mail/], ['tel', /phone|\btel\b|mobile|telefon/],
      ['given', /first.?name|\bfname\b|given|forename|vorname|pr[eé]nom/], ['family', /last.?name|\blname\b|surname|family.?name|nachname/],
      ['address2', /address.?(line)?.?2\b|addr.?2|apartment|suite|\bapt\b|address2|street2/], ['address1', /address.?(line)?.?1\b|addr.?1|street|address1|stra(ss|ß)e|\baddress\b/],
      ['city', /\bcity\b|\btown\b|locality|suburb|\bort\b|ville/], ['state', /\bstate\b|province|region|county/],
      ['postcode', /post.?code|\bzip\b|zip.?code|postal|\bplz\b/], ['country', /country|\bland\b|pays/],
      ['name', /full.?name|your.?name|^\s*name\b|\bname\s*$|recipient/]
    ];
    const idAc = { 'name': 'name', 'given-name': 'given', 'family-name': 'family', 'email': 'email', 'tel': 'tel', 'tel-national': 'tel', 'street-address': 'address', 'address-line1': 'address1', 'address-line2': 'address2', 'address-level2': 'city', 'address-level1': 'state', 'postal-code': 'postcode', 'country': 'country', 'country-name': 'country' };
    function idField(el) {
      if (!el || !el.tagName) return null;
      const t = typeOf(el);
      if (el.tagName === 'INPUT' && !['text', 'email', 'tel', ''].includes(t)) return null;
      if (cardField(el)) return null;
      const a = ac(el);
      for (const x of a) if (idAc[x]) return idAc[x];
      if (a.some(x => ['username', 'current-password', 'new-password', 'one-time-code', 'off', 'organization'].includes(x))) return null;
      if (t === 'email') return 'email';
      if (t === 'tel') return 'tel';
      const d = desc(el); if (!d.trim()) return null;
      if (/user|login|company|organi[sz]ation|business|search|coupon|promo|captcha|card|holder/.test(d)) return null;
      for (const [k, r] of idRx) if (r.test(d)) return el.tagName === 'TEXTAREA' && (k === 'address1') ? 'address' : k;
      return null;
    }
    function idForm() {
      const login = loginUsers();
      const all = [...document.querySelectorAll('input,select,textarea')].filter(el => visible(el) && !login.has(el));
      const f = {}; let kinds = 0;
      for (const el of all) { const k = idField(el); if (!k) continue; if (!f[k]) { f[k] = []; kinds++; } f[k].push(el); }
      return kinds >= 2 ? f : null;
    }
    // ---- values set the way typing would (frameworks listen for input / change)
    // 1.28.5: always the browser's own value setter (1.23 - 1.28.4 took the box's prototype's, which a page or framework can replace with
    // one that swallows the value), then an InputEvent "input" (insertText, as typing makes - a plain Event was ignored by pages that keep
    // their own copy of the value and put it back), change and keyup, in that order
    const nativeValue = el => Object.getOwnPropertyDescriptor(el.tagName === 'SELECT' ? HTMLSelectElement.prototype : el.tagName === 'TEXTAREA' ? HTMLTextAreaElement.prototype : HTMLInputElement.prototype, 'value');
    const valueOf = el => { try { return nativeValue(el).get.call(el); } catch (e) { return el.value; } };
    function setValue(el, v) {
      nativeValue(el).set.call(el, v);
      if (el.tagName === 'SELECT') { el.dispatchEvent(new Event('input', { bubbles: true })); el.dispatchEvent(new Event('change', { bubbles: true })); return; }
      let ie; try { ie = new InputEvent('input', { bubbles: true, composed: true, inputType: 'insertText', data: v }); } catch (e) { ie = new Event('input', { bubbles: true }); }
      el.dispatchEvent(ie); el.dispatchEvent(new Event('change', { bubbles: true }));
      el.dispatchEvent(new KeyboardEvent('keyup', { bubbles: true, composed: true }));
    }
    // 1.28.5: a login box, checked - the value must still be there after the page's own handlers ran; if not, once more the way the
    // browser's editing commands type (real input events); says whether it stuck
    function fillBox(el, v) {
      setValue(el, v); if (valueOf(el) === v) return true;
      try {
        const w = window.__hallowKeysWatch; if (w) w.quietUntil = Date.now() + 800;   // our own focus moves don't open the list again
        if (deepActive() !== el) el.focus({ preventScroll: true });
        if (el.select) el.select();
        document.execCommand('insertText', false, v);
      } catch (e) { }
      return valueOf(el) === v;
    }
    function choose(sel, test) { const o = [...sel.options].find(x => !x.disabled && test((x.value || '').trim().toLowerCase(), (x.text || '').trim().toLowerCase())); if (!o) return false; setValue(sel, o.value); return true; }
    const months = ['jan', 'feb', 'mar', 'apr', 'may', 'jun', 'jul', 'aug', 'sep', 'oct', 'nov', 'dec'];
    const countries = { gb: ['united kingdom', 'uk', 'great britain', 'britain', 'england', 'scotland', 'wales', 'northern ireland', 'gbr'], us: ['united states', 'united states of america', 'usa', 'us', 'america'], ca: ['canada', 'can'], au: ['australia', 'aus'], nz: ['new zealand', 'nzl'],
      ie: ['ireland', 'irl', 'eire'], de: ['germany', 'deutschland', 'deu'], fr: ['france', 'fra'], es: ['spain', 'españa', 'espana', 'esp'], it: ['italy', 'italia', 'ita'], nl: ['netherlands', 'the netherlands', 'holland', 'nederland', 'nld'], be: ['belgium', 'belgique', 'belgië', 'bel'],
      pt: ['portugal', 'prt'], se: ['sweden', 'sverige', 'swe'], no: ['norway', 'norge', 'nor'], dk: ['denmark', 'danmark', 'dnk'], fi: ['finland', 'suomi', 'fin'], pl: ['poland', 'polska', 'pol'], at: ['austria', 'österreich', 'aut'], ch: ['switzerland', 'schweiz', 'suisse', 'che'] };
    function countryCode(s) { s = (s || '').trim().toLowerCase().replace(/\./g, ''); if (!s) return null; if (countries[s]) return s; for (const k in countries) if (countries[k].includes(s)) return k; return null; }
    function chooseCountry(sel, country) { const want = countryCode(country), name = (country || '').trim().toLowerCase(); return choose(sel, (v, t) => (name && (t === name || v === name)) || (want && (countryCode(v) === want || countryCode(t) === want))); }

    function fillTotp(code) {
      const boxes = otpFields(); if (!boxes.length || !code) return 0;
      if (boxes.length === 1) { setValue(boxes[0], code); return 1; }
      for (let i = 0; i < boxes.length && i < code.length; i++) setValue(boxes[i], code[i]);
      return boxes.length;
    }
    function fillCard(c, onlyCvc) {
      const f = cardForm(); if (!f) return { filled: 0 };
      let n = 0;
      if (onlyCvc) { if (c.cvc) for (const el of f.cvc) { setValue(el, c.cvc); n++; } return { filled: n, needCvc: false }; }
      const digits = (c.number || '').replace(/\D/g, '');
      if (digits && f.number.length > 1) { let at = 0; for (const el of f.number) { const len = el.maxLength > 0 && el.maxLength < 10 ? el.maxLength : 4; setValue(el, digits.substr(at, len)); at += len; n++; } }
      else if (digits) { setValue(f.number[0], digits); n++; }
      if (c.holder) for (const el of f.name) { setValue(el, c.holder); n++; }
      const mm = c.expMonth, yyyy = c.expYear;
      if (mm && yyyy) {
        const yy = yyyy.slice(-2), mi = parseInt(mm, 10);
        for (const el of f.exp) {
          if (el.tagName === 'SELECT') { if (choose(el, (v, t) => v.replace(/\s/g, '').includes(mm + '/' + yy) || t.replace(/\s/g, '').includes(mm + '/' + yy))) n++; continue; }
          const hint = ((el.getAttribute('placeholder') || '') + ' ' + desc(el)).toLowerCase();
          const v = /yyyy/.test(hint) || (el.maxLength >= 7 && el.maxLength < 10 && !/yy\b/.test(hint)) ? mm + '/' + yyyy : el.maxLength === 4 ? mm + yy : /mm\s?-\s?yy/.test(hint) ? mm + '-' + yy : (/mm \/ yy/.test(hint) ? mm + ' / ' + yy : mm + '/' + yy);
          setValue(el, v); n++;
        }
        for (const el of f.month) {
          if (el.tagName === 'SELECT') { if (choose(el, (v, t) => parseInt(v, 10) === mi || parseInt(t, 10) === mi || t.startsWith(months[mi - 1]) || v.startsWith(months[mi - 1]))) n++; }
          else { setValue(el, el.maxLength === 1 ? String(mi) : mm); n++; }
        }
        for (const el of f.year) {
          if (el.tagName === 'SELECT') { if (choose(el, (v, t) => v === yyyy || t === yyyy || v === yy || t === yy || v.endsWith(yyyy))) n++; }
          else { setValue(el, el.maxLength === 2 || /\byy\b/.test(desc(el) + ' ' + (el.getAttribute('placeholder') || '').toLowerCase()) && !/yyyy/.test((el.getAttribute('placeholder') || '').toLowerCase()) ? yy : yyyy); n++; }
        }
      }
      return { filled: n, needCvc: f.cvc.length > 0 };
    }
    function fillIdentity(d) {
      const f = idForm(); if (!f) return { filled: 0 };
      let n = 0;
      const put = (k, v) => { if (!v || !f[k]) return; for (const el of f[k]) { if (el.tagName === 'SELECT') { if (k === 'country' ? chooseCountry(el, v) : choose(el, (a, b) => a === v.toLowerCase() || b === v.toLowerCase())) n++; } else { setValue(el, v); n++; } } };
      put('given', d.given); put('family', d.family); put('name', d.name); put('email', d.email); put('tel', d.tel);
      const oneLine = (d.address || '').split('\n').map(x => x.trim()).filter(Boolean).join(', ');
      if (f.address) for (const el of f.address) { setValue(el, el.tagName === 'TEXTAREA' ? d.address : oneLine); n++; }
      if (f.address1 && !f.address2) put('address1', oneLine); else { put('address1', d.address1); put('address2', d.address2); }
      put('city', d.city); put('postcode', d.postcode); put('country', d.country);
      return { filled: n };
    }
    // Instant login (Hallow Keys allowed it for this login on its own https site): send the form - top frame only, and only when the whole
    // page has exactly one visible password box
    function instantSubmit() {
      if (!secure) return false;
      const pw = passwords(); if (pw.length !== 1) return false; const p = pw[0];
      const isSubmit = x => visible(x) && (x.tagName === 'BUTTON' ? (x.getAttribute('type') || 'submit').toLowerCase() === 'submit' : (x.type || '').toLowerCase() === 'submit');
      const f = p.form;
      if (f) { const b = [...f.querySelectorAll('button,input[type=submit]')].find(isSubmit); try { if (f.requestSubmit) f.requestSubmit(b || undefined); else if (b) b.click(); else f.submit(); return true; } catch (e) { return false; } }
      const box = p.parentElement; const b = box && [...box.querySelectorAll('button,input[type=submit]')].find(visible);
      if (b) { b.click(); return true; }
      return false;
    }
    // the small "Hallow Keys" chip under a focused card or contact box: it only opens the browser's own key menu (nothing is filled from the page)
    function chips(kinds, dark, accent) {
      if (!/^#[0-9a-f]{6}$/i.test(accent || '')) accent = null;
      if (window.__hallowKeysChips) { const o = window.__hallowKeysChips; o.kinds = kinds; o.dark = dark; o.accent = accent; return 0; }
      const st = window.__hallowKeysChips = { kinds: kinds, dark: dark, accent: accent };
      let host = null;
      const hide = () => { if (host) { host.remove(); host = null; } };
      const show = (el, kind) => {
        hide(); host = document.createElement('div'); host.setAttribute('data-hallow-keys', 'chip');
        const r = el.getBoundingClientRect();
        host.style.cssText = 'position:fixed;z-index:2147483647;left:' + Math.max(0, r.left) + 'px;top:' + (r.bottom + 4) + 'px;';
        const sh = host.attachShadow({ mode: 'closed' });
        const dark = st.dark;
        const bg = dark ? '#16191d' : '#ffffff', fg = dark ? '#eceef1' : '#16181c', line = dark ? '#292e35' : '#d9dde3', acc = st.accent || (dark ? '#f08a3c' : '#c05a10');
        sh.innerHTML = '<style>button{all:initial;display:flex;align-items:center;gap:8px;font:600 12.5px "Segoe UI",system-ui,sans-serif;color:' + fg + ';background:' + bg + ';border:1px solid ' + line + ';border-radius:12px;padding:7px 12px;cursor:pointer;box-shadow:0 4px 16px rgba(0,0,0,.18)}button:hover{border-color:' + acc + '}button:focus-visible{outline:2px solid ' + acc + ';outline-offset:1px}i{width:8px;height:8px;border-radius:4px;background:' + acc + '}</style>' +
          '<button type="button" title="Opens Hallow Browser\'s key menu"><i></i>' + (kind === 'card' ? 'Fill a card from Hallow Keys' : 'Fill contact info from Hallow Keys') + '</button>';
        sh.querySelector('button').addEventListener('mousedown', e => e.preventDefault());
        sh.querySelector('button').addEventListener('click', e => { if (!e.isTrusted) return; hide(); try { chrome.webview.postMessage('hallow:keychip\t' + kind); } catch (x) { } });
        document.documentElement.appendChild(host);
      };
      const onBox = e => {
        const el = e.target; if (!el || !el.tagName || el === host) return;
        const k = st.kinds.indexOf('card') >= 0 && cardField(el) ? 'card' : st.kinds.indexOf('identity') >= 0 && idField(el) && idForm() ? 'identity' : null;
        if (k && visible(el)) show(el, k); else hide();
      };
      document.addEventListener('focusin', onBox, true);
      document.addEventListener('mousedown', onBox, true);   // a click into a box (also when the window doesn't have the keyboard yet)
      document.addEventListener('scroll', hide, true);
      return 1;
    }

    // 1.24: "Scan QR code on this page" - where the top page's square pictures are (in page pixels) and the pixels of its own canvases /
    // same-origin images; nothing is decoded here (Hallow Keys reads the codes). qrHint: a 2FA setup page with a QR-looking picture.
    function qrBoxes() {
      const vw = window.innerWidth, vh = window.innerHeight, out = [];
      for (const el of document.querySelectorAll('img, canvas, svg, object, [role=img]')) {
        if (out.length >= 12) break;
        const r = el.getBoundingClientRect();
        if (r.width < 40 || r.height < 40 || r.width > 2400 || r.height > 2400) continue;
        const k = r.width / r.height; if (k < 0.7 || k > 1.45) continue;
        if (r.right <= 0 || r.bottom <= 0 || r.left >= vw || r.top >= vh) continue;
        const s = getComputedStyle(el); if (s.display === 'none' || s.visibility === 'hidden' || parseFloat(s.opacity) < 0.1) continue;
        out.push(el);
      }
      return out;
    }
    function qrPixels(el) {
      try {
        if (el.tagName === 'CANVAS') return el.width >= 21 && el.height >= 21 && el.width * el.height <= 4000000 ? el.toDataURL('image/png') : null;
        if (el.tagName === 'IMG' && el.complete && el.naturalWidth >= 21 && el.naturalHeight >= 21) {
          const k = Math.min(1, 1024 / Math.max(el.naturalWidth, el.naturalHeight)); const c = document.createElement('canvas');
          c.width = Math.max(1, Math.round(el.naturalWidth * k)); c.height = Math.max(1, Math.round(el.naturalHeight * k));
          const g = c.getContext('2d'); g.fillStyle = '#fff'; g.fillRect(0, 0, c.width, c.height); g.imageSmoothingEnabled = false; g.drawImage(el, 0, 0, c.width, c.height);
          return c.toDataURL('image/png');
        }
      } catch (e) { }
      return null;
    }
    function qrHint() {
      if (!secure) return 0;
      const n = qrBoxes().filter(e => { const r = e.getBoundingClientRect(); return r.width >= 80; }).length;
      if (!n) return 0;
      const t = (document.body ? document.body.textContent || '' : '').slice(0, 50000);
      return /authenticator|two.?factor|2fa|two.?step|totp|qr.?code|mfa|verification app|security key app/i.test(t) ? n : 0;
    }

    // 1.26: inline suggestions. The list itself is the BROWSER's own window over the page (the page can't read it); this part only
    // tells the browser "a box of this kind is focused, here" - never a value - and, after you picked a row in that list, fills the
    // box you were in. Only visible boxes, only real (trusted) focus / clicks / keys, top frame only (like everything in this file).
    const isNewPw = el => ac(el).includes('new-password') || /\bnew|confirm|repeat|retype|again|create|choose/.test(desc(el));
    function inlineKind(el) {
      if (!el || el.tagName !== 'INPUT' || !visible(el)) return null;
      if (otpFields().includes(el)) return 'otp';
      if (typeOf(el) === 'password') { if (secure && cardField(el) && cardForm()) return 'card'; return isNewPw(el) ? 'newpw' : 'login'; }
      if (loginUsers().has(el)) return 'login';
      if (secure && cardField(el) && cardForm()) return 'card';
      if (secure && idField(el) && idForm()) return 'identity';
      if (userTypes.includes(typeOf(el)) && !passwords().length && (typeOf(el) === 'email' || ac(el).includes('username') || /user|e.?mail|login|account/.test(desc(el))) && !/search|coupon|promo|newsletter/.test(desc(el))) return 'login';   // a "username first" sign-in page
      return null;
    }
    function watch(kinds) {
      if (window.__hallowKeysWatch) { window.__hallowKeysWatch.kinds = kinds; return 0; }
      const st = { kinds: kinds }; let cur = null, seq = 0, raf = 0, blurT = 0, typed = null;
      const real = e => { const p = e.composedPath ? e.composedPath() : null; return p && p.length && p[0].nodeType === 1 ? p[0] : e.target; };   // 1.28.5: the box itself inside an open shadow root
      // the box you're in, for the fill after your pick (a read-only getter the page can't replace once it's there)
      try { Object.defineProperty(window, '__hallowKeysCur', { value: () => cur, writable: false, configurable: false, enumerable: false }); } catch (e) { return 0; }
      window.__hallowKeysWatch = st;
      const post = m => { try { chrome.webview.postMessage('hallow:kf\t' + JSON.stringify(m)); } catch (e) { } };
      const box = el => { const r = el.getBoundingClientRect(); return [Math.round(r.left), Math.round(r.top), Math.round(r.width), Math.round(r.height)]; };
      const gone = () => { if (cur) { cur = null; post({ e: 'blur' }); } };
      const open = el => {
        if (st.quietUntil && Date.now() < st.quietUntil) return;   // 1.28.5: a fill moving the focus itself
        const k = inlineKind(el);
        if (!k || st.kinds.indexOf(k) < 0) { gone(); return; }
        clearTimeout(blurT); cur = el; seq++; typed = null;
        post({ e: 'focus', k: k, r: box(el), s: seq });
      };
      document.addEventListener('mousedown', e => { if (!e.isTrusted) return; const t = real(e); if (t && t.tagName === 'INPUT') open(t); }, true);   // also a click into the box you're already in (the list again)
      document.addEventListener('focusin', e => { if (!e.isTrusted) return; const t = real(e); if (t === cur) return; if (t && t.tagName === 'INPUT') open(t); else gone(); }, true);
      document.addEventListener('focusout', e => { if (!e.isTrusted || real(e) !== cur) return; clearTimeout(blurT); blurT = setTimeout(() => { if (cur && deepActive() !== cur) gone(); }, 150); }, true);
      document.addEventListener('keydown', e => {
        if (!e.isTrusted || real(e) !== cur) return;
        if (e.key === 'Escape') post({ e: 'esc' }); else if (e.key === 'ArrowDown') post({ e: 'down' }); else if (e.key === 'ArrowUp') post({ e: 'up' }); else if (e.key === 'Tab') gone();   // 1.27: arrow up = the list's last row
      }, true);
      // 1.29.2: typing in a username / email box with the list open filters it (like Chrome): what's in THAT box (never a password box,
      // only your own typing - a fill's own events aren't trusted) goes to the browser's list, which searches Hallow Keys with it
      document.addEventListener('input', e => {
        if (!e.isTrusted || !cur || real(e) !== cur || typeOf(cur) === 'password' || inlineKind(cur) !== 'login') return;
        const q = String(valueOf(cur) || '').slice(0, 100); if (q === typed) return; typed = q;
        post({ e: 'type', q: q, s: seq });
      }, true);
      const moved = () => { if (!cur || raf) return; raf = requestAnimationFrame(() => { raf = 0; if (!cur) return; if (!cur.isConnected || !visible(cur)) { gone(); return; } post({ e: 'move', r: box(cur), s: seq }); }); };
      window.addEventListener('scroll', moved, true); window.addEventListener('resize', moved);
      return 1;
    }
    // 1.30: a 2FA box appearing without a page load (shown by script / CSS) -> { e: "otp", n } to the browser, at most once a second
    function otpWatch() {
      if (window.__hallowKeysOtp) return 0;
      try { Object.defineProperty(window, '__hallowKeysOtp', { value: 1, writable: false, configurable: false, enumerable: false }); } catch (e) { return 0; }
      let had = otpFields().length > 0, t = 0, last = 0, href = location.href;
      const look = () => {
        t = 0; const n = otpFields().length; const moved = location.href !== href; href = location.href;
        if (n > 0 && (!had || moved) && Date.now() - last >= 1000) { last = Date.now(); try { chrome.webview.postMessage('hallow:kf\t' + JSON.stringify({ e: 'otp', n: Math.min(n, 8) })); } catch (e) { } }
        had = n > 0;
      };
      const soon = () => { if (!t) t = setTimeout(look, 250); };
      try { new MutationObserver(soon).observe(document.documentElement, { childList: true, subtree: true, attributes: true, attributeFilter: ['style', 'class', 'hidden', 'aria-hidden', 'type', 'disabled'] }); } catch (e) { return 0; }
      window.addEventListener('popstate', soon); window.addEventListener('hashchange', soon);
      return 1;
    }
    // the box the fill is for: the focused one, else the one the list opened under (visible and still in the page)
    function target(test) {
      let c = null; try { c = typeof window.__hallowKeysCur === 'function' ? window.__hallowKeysCur() : null; } catch (e) { }
      for (const el of [deepActive(), c]) if (el && el.tagName === 'INPUT' && el.isConnected && el.ownerDocument === document && visible(el) && test(el)) return el;
      return null;
    }
    function userBefore(p) {
      const scope = scopeOf(p); const i = scope.indexOf(p);
      for (let j = i - 1; j >= 0; j--) { const c = scope[j]; if (userTypes.includes(typeOf(c)) && visible(c) && !cardField(c)) return c; if (c.type === 'password') break; }
      return null;
    }
    // 1.28.5: only visible, editable boxes (a hidden or read-only username box - Google's "identifier" - is never filled); each box is
    // checked after the fill (fillBox); pwBad = there was a password box and the password didn't stay in it (the browser then offers
    // "Couldn't fill this page - Copy password"); a username box that already holds the username is left alone
    function fillLogin(user, pass) {
      const t = target(el => typeOf(el) === 'password' || userTypes.includes(typeOf(el)));
      let p = null, u = null;
      if (t && typeOf(t) === 'password') p = t;
      else if (t) {
        const scope = scopeOf(t);
        p = scope.slice(scope.indexOf(t) + 1).find(x => typeOf(x) === 'password' && visible(x)) || null;
        if (p || inlineKind(t) === 'login') u = t;
      }
      if (!p && !u) p = passwords()[0] || null;
      if (p && !u) u = userBefore(p);
      if (!p && !u) return { filled: 0, pw: 0 };
      let n = 0, pwBad = false;
      if (u && user) { if (valueOf(u) === user || fillBox(u, user)) n++; }
      if (p && pass) { if (fillBox(p, pass)) n++; else pwBad = true; }
      // back to the box you were in, if a retry moved the focus
      if (t && deepActive() !== t && t.isConnected) try { const w = window.__hallowKeysWatch; if (w) w.quietUntil = Date.now() + 800; t.focus({ preventScroll: true }); } catch (e) { }
      return { filled: n, pw: p ? 1 : 0, pwBad: pwBad };
    }
    // 1.28.5: a moment after a fill - is the password still in a visible password box? (a page can put its own value back later)
    function checkLogin(pass) {
      const boxes = passwords();
      return { boxes: boxes.length, ok: !pass || !boxes.length || boxes.some(b => valueOf(b) === pass) };
    }
    // 1.28.5: which account this page is for - the page's own text, never a value from Hallow Keys: a username box the page filled itself
    // that you can't edit (hidden / read-only, like Google's "identifier" on its "verify it's you" page), an account chip's data-email /
    // data-identifier, or an email address shown near the password box. The browser only uses it to sort the list ("For <account>").
    const emailRe = /[A-Za-z0-9._%+'-]{1,64}@[A-Za-z0-9-]{1,63}(?:\.[A-Za-z0-9-]{1,63})*\.[A-Za-z]{2,24}/;
    const okHint = v => { v = (v || '').trim(); return v.length >= 3 && v.length <= 200 && !/[\r\n\t<>]/.test(v) ? v : null; };
    function accountHint() {
      const pw = passwords();
      // a username box the page keeps for itself
      for (const el of [...document.querySelectorAll('input')].concat(shadowAll('input')).slice(0, 400)) {
        const ty = typeOf(el); if (!['text', 'email', 'hidden', ''].includes(ty)) continue;
        const a = ac(el), nm = (el.getAttribute('name') || '') + ' ' + (el.id || '');
        if (!(a.includes('username') || a.includes('email') || /^\s*(identifier|identity|username|user_?name|user|email|e-?mail|login|loginfmt|account|acct)\b/i.test(nm))) continue;
        if (ty !== 'hidden' && visible(el)) continue;   // a box you type into says what you typed, not which account the page is for
        if (ty === 'hidden' && !pw.length) continue;     // a hidden field only counts on a password page
        const v = okHint(valueOf(el)); if (v && (ty !== 'hidden' || emailRe.test(v) || a.includes('username'))) return { a: v, src: 'field' };
      }
      // an account chip
      for (const el of document.querySelectorAll('[data-email],[data-identifier],[data-username]')) {
        const v = okHint(el.getAttribute('data-email') || el.getAttribute('data-identifier') || el.getAttribute('data-username'));
        if (v && (el.getClientRects().length || el.hasAttribute('data-email'))) return { a: v, src: 'chip' };
      }
      // an email shown near the password box (the box's form, then up to 5 levels around it)
      const base = pw[0] || target(el => userTypes.includes(typeOf(el)));
      if (base) {
        let box = base.form || base.parentElement;
        for (let i = 0; i < 6 && box; i++, box = up(box)) {
          const tw = document.createTreeWalker(box, NodeFilter.SHOW_TEXT); let n, k = 0;
          while ((n = tw.nextNode()) && k++ < 400) {
            const m = emailRe.exec(n.nodeValue || ''); if (!m) continue;
            const pe = n.parentElement; if (!pe || !pe.getClientRects().length || /^(SCRIPT|STYLE|NOSCRIPT|TEMPLATE)$/.test(pe.tagName)) continue;
            return { a: m[0], src: 'text' };
          }
        }
      }
      return { a: '', user: pw.some(p => userBefore(p)) ? 1 : 0 };   // user: the page has a username box you type into (then the username-first step isn't its account)
    }
    // a strong password into the new-password box you're in and its "confirm" box (never into a "current password" box)
    function fillGen(pw) {
      const base = target(el => typeOf(el) === 'password') || passwords().find(isNewPw);
      if (!base || !pw) return { filled: 0 };
      const scope = (base.form ? [...base.form.querySelectorAll('input[type=password]')] : passwords()).filter(visible);
      const boxes = [base].concat(scope.slice(scope.indexOf(base) + 1).filter(isNewPw));
      boxes.forEach(b => setValue(b, pw));
      return { filled: boxes.length };
    }

    let out;
    switch (HK_ACTION) {
      // what the page has (no values): password boxes, a 2FA box, a card form (https only), a contact form (https only)
      case 'probe': { const cf = secure ? cardForm() : null; out = { r: 'ok', pw: passwords().length, otp: otpFields().length, card: !!cf, cvc: !!(cf && cf.cvc.length), identity: secure && !!idForm(), qr: qrHint() }; break; }
      case 'totp': out = { r: 'ok', filled: fillTotp(HK_DATA.totp) }; break;
      case 'card': out = secure ? Object.assign({ r: 'ok' }, fillCard(HK_DATA, HK_DATA.onlyCvc === true)) : { r: 'http' }; break;
      case 'identity': out = secure ? Object.assign({ r: 'ok' }, fillIdentity(HK_DATA)) : { r: 'http' }; break;
      case 'instant': out = { r: 'ok', submitted: instantSubmit() }; break;
      case 'chips': out = { r: 'ok', on: chips(HK_DATA.kinds || [], HK_DATA.dark === true, HK_DATA.accent) }; break;
      case 'watch': out = { r: 'ok', on: watch(HK_DATA.kinds || []) }; break;   // 1.26
      case 'otpwatch': out = { r: 'ok', on: otpWatch() }; break;   // 1.30
      case 'login': out = Object.assign({ r: 'ok' }, fillLogin(HK_DATA.username, HK_DATA.password)); break;   // 1.26: after your pick in the list
      case 'gen': out = Object.assign({ r: 'ok' }, fillGen(HK_DATA.password)); break;   // 1.26: "Use a strong password"
      case 'check': out = Object.assign({ r: 'ok' }, checkLogin(HK_DATA.password)); break;   // 1.28.5: did the password stay?
      case 'account': out = Object.assign({ r: 'ok' }, accountHint()); break;   // 1.28.5: which account the page is for (the page's own text)
      case 'qr': out = secure ? { r: 'ok', vw: window.innerWidth, vh: window.innerHeight, rects: qrBoxes().map(e => { const r = e.getBoundingClientRect(), x = Math.max(0, r.left), y = Math.max(0, r.top); return [x, y, Math.min(window.innerWidth, r.right) - x, Math.min(window.innerHeight, r.bottom) - y]; }), images: qrBoxes().slice(0, 6).map(qrPixels).filter(Boolean) } : { r: 'http' }; break;   // 1.24
      default: out = { r: 'unknown' };
    }
    HK_DATA = null;
    return JSON.stringify(out);
  } catch (e) { HK_DATA = null; return JSON.stringify({ r: 'error' }); }
})
