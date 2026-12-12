# osu! (lazer) on your own TestFlight, built from Windows

This repo has no osu! code in it. It holds a GitHub Actions workflow that, on a
GitHub-hosted **macOS** machine:

1. checks out the official [ppy/osu](https://github.com/ppy/osu) source (latest release by default),
2. picks the same Xcode and .NET iOS workload versions that ppy's own CI uses for that version,
3. swaps in **your** bundle ID, signs with **your** Apple Distribution certificate,
4. uploads the `.ipa` to **your** TestFlight.

You never need a Mac. All you need is a paid **Apple Developer Program** membership
($99/yr) and a GitHub account.

> **Personal use only.** osu!'s code is MIT, but the osu! name, logo and bundled
> resources belong to ppy and have their own licences. Use **Internal Testing**
> (you plus App Store Connect team members, no Beta App Review). Do not turn on
> External Testing or a public link, and do not submit it to the App Store.

---

## Part 1: Apple (one time, about 30 minutes)

All of this happens at <https://developer.apple.com/account> and <https://appstoreconnect.apple.com>.

### 1. Choose a bundle ID
Pick something only you would own, e.g. `com.yourname.osulazer`. It is used in every step below.

### 2. Register the App ID
**Certificates, Identifiers & Profiles → Identifiers → +** → *App IDs* → *App*
- Description: anything
- Bundle ID: **Explicit**, your bundle ID
- Capabilities: leave everything off (osu! uses no special entitlements)

### 3. Create a distribution certificate
On this PC, open **Git Bash** in this folder and run:

```bash
./signing/make-signing-files.sh csr
```

This writes a private key and `ios_distribution.csr` to `secrets/` (git-ignored, so it is never committed).

Then **Certificates → +** → **Apple Distribution** → upload the `.csr` → download the `.cer`.

```bash
./signing/make-signing-files.sh p12 ~/Downloads/distribution.cer
```

It asks you to choose a password. Remember it: it goes into a GitHub secret later.

### 4. Create the provisioning profile
**Profiles → +** → **Distribution → App Store Connect** → pick your App ID → pick
the certificate you just made → name it (e.g. `osu TestFlight`) → download the
`.mobileprovision`.

### 5. Create the app record
App Store Connect → **Apps → + → New App**
- Platform: iOS
- Name: has to be unique across the whole App Store, so `osu!` is taken. Use
  something like `osu lazer (yourname)`. Only you will see it.
- Bundle ID: pick yours from the list
- SKU: anything, e.g. `osulazer-personal`

### 6. Create an App Store Connect API key (used for the upload)
App Store Connect → **Users and Access → Integrations → App Store Connect API →
Team Keys → +**
- Access: **App Manager**
- Download the `.p8`. **Apple lets you download it only once.**
- Write down the **Key ID** (in the table) and the **Issuer ID** (above the table).

---

## Part 2: GitHub (one time)

### 1. Put this folder on GitHub
In GitHub Desktop: **File → Add local repository** → this folder → *Publish repository*.

- **Public** repo: macOS build minutes are free and unlimited. Nothing secret is
  in the repo, and secrets are never shown in logs.
- **Private** repo: macOS minutes count 10× against your free 2,000 minutes a
  month, which is about 200 macOS minutes. A build takes roughly 30–60 minutes.

### 2. Turn the files into secret values
```bash
./signing/make-signing-files.sh b64 secrets/ios_distribution.p12
./signing/make-signing-files.sh b64 ~/Downloads/osu_TestFlight.mobileprovision
./signing/make-signing-files.sh b64 ~/Downloads/AuthKey_XXXXXXXXXX.p8
```
Each one writes a `.b64.txt` file in `secrets/`. Open it in Notepad and copy all of it.

### 3. Add secrets and a variable
Repo → **Settings → Secrets and variables → Actions**

| Kind | Name | Value |
|---|---|---|
| Secret | `IOS_DIST_CERT_P12_BASE64` | contents of `ios_distribution.p12.b64.txt` |
| Secret | `IOS_DIST_CERT_PASSWORD` | the .p12 password you chose |
| Secret | `IOS_PROVISION_PROFILE_BASE64` | contents of the `.mobileprovision.b64.txt` |
| Secret | `ASC_KEY_ID` | API Key ID |
| Secret | `ASC_ISSUER_ID` | API Issuer ID |
| Secret | `ASC_KEY_P8_BASE64` | contents of the `.p8.b64.txt` |
| **Variable** (Variables tab) | `IOS_BUNDLE_ID` | your bundle ID, e.g. `com.yourname.osulazer` |

Once they're in GitHub, you can delete the `.b64.txt` files. Keep `secrets/`
backed up somewhere private: you need the key to make a new `.p12`.

---

## Part 3: Build and install (each time you want a new version)

1. Repo → **Actions → "osu! iOS → TestFlight" → Run workflow**. Keep the
   defaults: osu! `2026.1005.0-lazer` with workload set `10.0.401`.

   > **Why not the latest osu!?** Since `2026.1115.0`, osu! builds with
   > **Xcode 27**, but GitHub's Macs only go up to Xcode 26.6 so far.
   > `2026.1005.0-lazer` is the newest release ppy built with Xcode 26.6.
   > Once Xcode 27 appears in GitHub's
   > [macos-26 image list](https://github.com/actions/runner-images/blob/main/images/macos/macos-26-arm64-Readme.md)
   > (or a `macos-27` image exists, in which case change `runs-on`), clear **both**
   > boxes to build the latest release.
2. When it turns green, Apple takes about 5–30 minutes to process the build. You
   get an email when it's done. osu!'s own Info.plist already answers the
   export-compliance question (`ITSAppUsesNonExemptEncryption = false`), so builds
   shouldn't stop at "Missing Compliance". If one does, choose **Manage → None of
   the algorithms mentioned above**.
   The Release build alone can take over an hour on GitHub's Macs. That's normal.
3. First time only: App Store Connect → your app → **TestFlight → Internal
   Testing → +** → create a group → add yourself.
4. On your iPhone, install **TestFlight** from the App Store, sign in with the same
   Apple ID, and install osu!.

TestFlight builds expire after **90 days**. Run the workflow again to get a fresh one.

### If osu! crashes

- **osu!'s logs:** with **Show osu!'s folder in the Files app** ticked (the default),
  open the iPhone **Files** app → **On My iPhone → osu! → logs**. The newest
  `runtime` log usually ends with the error.
- **Startup probe:** tick **Add the startup probe** (off by default) and osu! writes
  `startup-probe.txt` to that same folder before the game starts. It decodes one
  font image the ways osu! does and records any error, which osu!framework normally
  hides. The code is in `patches/StartupProbe.cs`. This is how the launch crash below
  was found.
- **Known fix, already applied:** osu! 2026.1005.0 crashed at launch because
  `osu.iOS.props` uses `ppy.osu.Framework.iOS` 2026.921.0 while `osu.Game` uses
  `ppy.osu.Framework` 2026.921.1. In 2026.921.1 an image-decoding method changed, so
  every image failed to load (`MissingMethodException`, which shows up in the logs as
  a NullReferenceException in `RawCachingGlyphStore`). The workflow now sets the iOS
  package to the same version as osu.Game's.
- **Crash reports:** after a crash, tap **Share** when TestFlight asks. The report then
  appears in App Store Connect → your app → **TestFlight → Crashes**.
- **Debug symbols:** each run saves `osu-iOS-dSYM-<build>` under **Artifacts** on
  the run's page. It's needed to turn a crash report's addresses into method names,
  and only matches crash reports from that same build.

---

## Troubleshooting

| Symptom | Fix |
|---|---|
| Job stuck in **Queued** | The `runs-on: macos-26` label no longer exists. Change it to the newest `macos-*` label in GitHub's runner docs. |
| *"osu! … is built with Xcode_XX, which this runner doesn't have"* | That osu! release needs a newer Xcode than GitHub offers. Build an older release, or wait for GitHub to update the image. |
| *"ppy's CI doesn't pin an iOS workload"* | Older osu! releases don't pin one. Put a workload set matching that release's Xcode in the **ios_workload** box (`10.0.401` for Xcode 26.x). |
| `Workload installation failed … conflicts with manifest` | The workload set doesn't match the .NET SDK band. Leave the workflow's own .NET setup alone; don't add another `setup-dotnet` step. |
| `MAC verification failed` / `security: SecKeychainItemImport` | The .p12 wasn't made by the helper (OpenSSL 3 without `-legacy`), or the password secret is wrong. |
| *Profile is for … but IOS_BUNDLE_ID is …* | The profile was made for a different App ID. Make a new profile for your bundle ID. |
| *No signing identity / provisioning profile doesn't include certificate* | Make the profile again and pick the certificate whose `.p12` you uploaded. |
| Upload fails with *bundle version must be higher* | Each upload needs a larger `BUILD_NUMBER` than the last; see the *Compute version numbers* step. |
| Upload fails with *No suitable application records* | The app record (Part 1, step 5) is missing, or it uses a different bundle ID. |

You can **log in** and play in this build. osu!'s servers may not accept online
scores from a build that isn't one of ppy's official ones.
