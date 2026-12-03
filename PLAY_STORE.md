# Publishing FruitSlasha on Google Play

Everything technical is already set up in the project:

| Requirement | Status |
|---|---|
| Android App Bundle (.aab), built and signed in GitHub Actions | ✅ `release-aab` job |
| Target API 36 (required for new apps), min API 25, 64-bit (arm64) + 32-bit | ✅ verified in the built APK |
| Version code increases automatically on every CI build | ✅ GitHub run number |
| AdMob app ID in the manifest; release builds use your real ad units | ✅ |
| Google consent message (UMP) for EEA/UK users, plus a "privacy choices" button | ✅ |
| Privacy policy | ✅ [`PRIVACY.md`](PRIVACY.md) |
| Store icon 512×512 and feature graphic 1024×500 | ✅ [`store/`](store) |

Debug APKs always show **Google test ads**. Never tap real ads on your own phone, because AdMob can suspend accounts for invalid clicks. Only the signed release bundle uses your real ad units.

---

## 1. Create your upload key (once, on your Mac)

You don't need Java; macOS already has `openssl`. Choose a strong password and **save it in a password manager**. Open **Terminal** and run these one at a time, replacing `YOUR_PASSWORD`:

```bash
mkdir -p ~/fruitslasha-keys && cd ~/fruitslasha-keys
openssl req -x509 -newkey rsa:2048 -sha256 -days 10000 -nodes \
  -keyout key.pem -out cert.pem -subj "/CN=Robert Langat/O=FruitSlasha"
openssl pkcs12 -export -inkey key.pem -in cert.pem -name fruitslasha \
  -out fruitslasha-upload.keystore -passout pass:YOUR_PASSWORD
rm key.pem
base64 -i fruitslasha-upload.keystore | pbcopy
```

The last command copies the key, encoded as text, to your clipboard. **Back up `~/fruitslasha-keys/fruitslasha-upload.keystore`**, for example on a USB stick or in cloud storage. Never commit it to Git.

## 2. Add the signing secrets on GitHub

Go to repo **Settings → Secrets and variables → Actions → New repository secret**:

| Name | Value |
|---|---|
| `ANDROID_KEYSTORE_BASE64` | paste (Cmd+V) from step 1 |
| `ANDROID_KEYSTORE_PASS` | your password |
| `ANDROID_KEYALIAS_NAME` | `fruitslasha` |
| `ANDROID_KEYALIAS_PASS` | the same password |

## 3. Build the signed bundle

1. Open **Actions → Test and build Android → Run workflow**.
2. Choose branch `feature/fruitslasha-game`, tick **"Also build a signed .aab for Google Play"**, then click **Run workflow**.
3. When the run is green, scroll to **Artifacts** and download **FruitSlasha-release-aab**. Unzip it to get `FruitSlasha-release.aab`.

## 4. Set up the app in Play Console

1. **Create app:** name *FruitSlasha*, type **Game**, **Free**. Accept the declarations.
2. **App content** (left menu → Policy → App content):
   - **Privacy policy:** `https://github.com/robertlangat/fruitslasha/blob/feature/fruitslasha-game/PRIVACY.md`.
   - **Ads:** **Yes**, my app contains ads.
   - **App access:** All functionality is available without special access.
   - **Content rating:** fill in the IARC questionnaire with category Game, no violence against people, no blood, no gambling, no user interaction or sharing. Cartoon fruit slicing usually rates *Everyone / PEGI 3*.
   - **Target audience:** choose **13 and over**. Including under-13s puts the app under the Families policy, which needs extra ad settings.
   - **Advertising ID:** **Yes**, used for **Advertising or marketing** (and Analytics).
   - **Data safety:** see the answers below.
   - Government app, financial features, health, news: **No**.
3. **Store listing** (Grow → Store presence → Main store listing): use the text and graphics below.
4. **Testing:** personal developer accounts created after November 2023 must run a **closed test with at least 12 testers for 14 days** before Production can be requested. Create a **Closed testing** track, upload the `.aab`, add testers by email or Google Group, and share the opt-in link. After 14 days, apply for production access.
5. Accept **Play App Signing** when you upload the first bundle. Google holds the app signing key, and your keystore becomes the *upload* key, which can be reset if it's ever lost.

## 5. Link AdMob

After the app is live on Play, go to AdMob → **Apps → FruitSlasha → App settings → Add app store details** and link it to the Play listing. Later, if you have a website, publish an `app-ads.txt` there and enter the site URL on the Play listing.

---

## Store listing text

**App name** (max 30): `FruitSlasha: Slice the Fruit`

**Short description** (max 80):
`Swipe to slice flying fruit, dodge the bombs and chain huge combos!`

**Full description:**
```
Grab your blade and get slicing! FruitSlasha is a juicy 3D arcade game: swipe across
flying oranges, pineapples, bananas, coconuts, watermelons, mangoes and more, watch them
split in a burst of juice, and steer clear of the hissing bombs.

SLICE 3 OR MORE IN ONE SWIPE for big combo bonuses and chase your personal best in
four free game modes:

• CLASSIC – Three lives. Every fruit you miss and every bomb you hit costs a life.
• TIME – 60 seconds of non-stop slicing. Bombs burn 5 seconds off the clock.
• PIPELINE – Fruit streams up three lanes in ever-faster waves. Keep your streak alive
  to multiply your score.
• ONE SHOT – Just one swipe per wave. Line it up and slice every fruit, or it's over.

FEATURES
• Colourful 3D fruit with satisfying slices, juice splats and sound
• Fast, responsive swipe controls built for phones
• Personal bests saved for every mode
• Quick tutorial to get you slicing in seconds
• Plays offline, no account needed
• Free to play, supported by ads

How high can you slice?
```

**Category:** Game → Arcade  **Tags:** Arcade, Casual, Offline
**Contact email:** your email (required, shown publicly)

**Graphics**
- App icon: [`store/icon-512.png`](store/icon-512.png)
- Feature graphic: [`store/feature-graphic.png`](store/feature-graphic.png)
- Phone screenshots: **2–8 required**. Take them on your phone while playing the release or debug build: the home screen, mode select, mid-slice with juice, a combo popup, and the results screen. Portrait 1080×1920 or similar is ideal. (Debug builds show a "Development Build" label and test ads, so the cleanest screenshots come from the closed-test release build.)

---

## Data safety answers

These follow Google's guidance for apps using the Google Mobile Ads SDK (https://developers.google.com/admob/android/privacy/play-data-disclosure). Check that page in case Google has updated it.

- **Does your app collect or share any of the required user data types?** Yes
- **Is all of the user data collected by your app encrypted in transit?** Yes
- **Do you provide a way for users to request that their data is deleted?** No (there's no account; game data stays on the device)

| Data type | Collected | Shared | Purposes | Optional? |
|---|---|---|---|---|
| Location → **Approximate location** (IP address) | Yes | Yes | Advertising or marketing, Analytics, Fraud prevention | Required |
| App activity → **App interactions** (ad views/clicks) | Yes | Yes | Advertising or marketing, Analytics | Required |
| App info and performance → **Crash logs**, **Diagnostics** | Yes | Yes | Analytics, Fraud prevention | Required |
| Device or other IDs → **Device or other IDs** (advertising ID) | Yes | Yes | Advertising or marketing, Analytics, Fraud prevention | Required |

All of the above is processed ephemerally or by Google's SDK; FruitSlasha itself stores only scores and settings on the device.

---

## Release checklist
- [ ] Keep the `feature/fruitslasha-game` branch and `PRIVACY.md` in place (the privacy policy link points at it), or update the link in Play Console and `GameConfig` if you rename the branch
- [ ] Signing secrets added and the signed `.aab` built
- [ ] Tested the debug APK on a phone: test ads show on menus and results, not during play, and an interstitial appears after every 2nd finished run when leaving results
- [ ] Play Console app content, store listing and data safety completed
- [ ] Closed test running (12+ testers, 14 days), then production access requested
- [ ] AdMob app linked to the Play listing
- [ ] For each update: run the release build again (the version code rises automatically) and upload the new `.aab`
