# Installing AU-TECH LevelPlay Mediation

There are two supported ways to add this package to a Unity project.

## 1. Package Manager — git URL (recommended)

`Window → Package Manager → +  → Add package from git URL…` and paste:

```
https://github.com/HaseebDev/LevelPlay-Mediation-Package.git#stable
```

To pin an exact release instead, replace `#stable` with the tag.

```
https://github.com/HaseebDev/LevelPlay-Mediation-Package.git#v2.0.0
```

For the AU-TECH branch, merge this entry into `Packages/manifest.json`.

```json
{
  "dependencies": {
    "com.autech.levelplay-mediation": "https://github.com/HaseebDev/LevelPlay-Mediation-Package.git#stable"
  }
}
```

## 2. `.unitypackage` from a GitHub Release

1. Open the [Releases page](https://github.com/HaseebDev/LevelPlay-Mediation-Package/releases).
2. Download `com.autech.levelplay-mediation-<version>.unitypackage`.
3. In Unity: `Assets → Import Package → Custom Package…` and select the file.
   (Imports the package under `Assets/AutechLevelPlay`.)

## Requirements

- **Unity 6** or newer.
- The **LevelPlay (Ads Mediation)** SDK — `com.unity.services.levelplay`
  **9.5.1 or newer** (declared as a dependency; Package Manager resolves it
  automatically for method 1). Install it from the Unity Registry if you use method 2.
- **TMP Essential Resources**, for the consent form. The TMP code ships inside
  `com.unity.ugui` on Unity 6, but the font asset its labels point at does not: import it
  once via *Window > TextMeshPro > Import TMP Essential Resources*. Without it the labels
  resolve no font and render blank, so the package refuses to show the form rather than
  ask someone to consent to text they cannot read, and the build fails with that message.
  You only need it while **Use Local Consent** is on, which is the default.

## Upgrading from 1.x (InMobi CMP removed)

Version 1.x could also collect consent with the InMobi CMP. That path is gone and the
package's own form is the only one left.

1. **Delete the InMobi plugin from your project** if you had imported it: `Assets/InMobi`,
   or `Assets/Samples/Autech LevelPlay Mediation/<version>/InMobi CMP`. Updating the
   package does not remove a sample you imported.
   If you installed 1.x from the `.unitypackage`, also delete
   `Assets/AutechLevelPlay/Scripts/ConsentManager.cs` and
   `Assets/AutechLevelPlay/Editor/InMobiCmpDependency.cs`: importing the new file leaves
   them behind, and the first one no longer compiles.
2. Run **Assets > External Dependency Manager > Android Resolver > Force Resolve**, so its
   Android libraries leave `mainTemplate.gradle`. For iOS, make a clean Xcode export so the
   `InMobiCMP` pod is not carried over.
3. Import TMP Essential Resources (see Requirements).
4. Remove any use of the deleted API from your code: `AdsManager.Consent`,
   `ConsentManager`, `ConsentProvider.InMobiCmp`, `AdsManagerSettings.CmpPCode`,
   `AdsManagerSettings.CmpShowIdfaPopup` and `AttManager.WaitForResolutionAsync`.

Bootstraps you already saved keep working. One that had the InMobi toggle on, which was the
default even without a p-code, now shows the local form. One that used the local form keeps
it, and one with both toggles off still collects nothing. Players who answered the InMobi
popup are asked once more by the local form.

**If your own code runs a different CMP, untick Use Local Consent on the bootstrap.**
Otherwise the local form shows as well and clears the `IABTCF_*` values your CMP stored.

## Consent

For AU-TECH games using GameAnalytics, install the wrapper and SDK using the analytics wrapper’s installation guide. Keep one impression subscriber.

The package collects consent with its own form. It is on by default: **Use Local Consent**
on the **LevelPlayBootstrap** prefab (Inspector -> *Consent & Privacy*). No account or
plugin import is needed.

With **Use Local Consent** off, the package collects no consent at all: no form, no GDPR
decision passed to the networks, and the privacy-options button is hidden
(`ShouldShowPrivacyOptionsButton()` returns false). The Inspector warns about it. Only use
that state if your own code collects consent. On iOS, `requestAttAuthorization` is then the
only thing that raises the ATT prompt.

What it does:

1. Shows the package's consent form on first launch, with two choices:
   personalised ads and analytics.
2. Stores the answer on the device (`PlayerPrefs`).
3. Hands the ads decision to **LevelPlay**, which passes it to the mediated adapters.
   LevelPlay also puts it in its bid request, which is the route for **Meta**, because
   Meta's adapter has no consent call. See "Optional: keep Meta off for players who
   decline" below.
4. Stays reachable: the existing privacy-options entry point
   (`AdsManager.Instance.ShowPrivacyOptionsForm()`) reopens the same form, and
   changing the answer pushes the new decision to the networks again.

The analytics answer is stored and readable via
`AdsManager.Instance.LocalConsent.AnalyticsGranted`. Nothing in this package
consumes it yet.

**This form is not an IAB TCF CMP and is not Google-certified.** It writes no
`IABTCF_*` values. Before showing it, the package clears any `IABTCF_*` values an earlier
version of your game left on the device, so an old "yes" cannot override a new "no".
Google requires a certified CMP to serve personalised AdMob ads in the EEA, the UK and
Switzerland, so do not use this form with AdMob demand there.

**Requires TMP Essentials** in your project (*Window -> TextMeshPro -> Import TMP
Essential Resources*), because the form's labels are TextMeshPro. Most projects
already have them.

### Optional: keep Meta off for players who decline

Checked in the Android adapters: Unity Ads passes the player's answer to its SDK, but the
Meta adapter (5.4.0 and 5.8.0) has no consent handler. Meta's route is bidding: the
LevelPlay SDK (checked in Android 9.6.0) includes the form's answer in its bid request, and
Unity's GDPR table lists Meta as supporting consent there. What LevelPlay's servers then send
to Meta cannot be seen from the app. Pangle's adapter only logs a message.

To leave Meta out completely for players who decline, add a rule in the LevelPlay dashboard.
LevelPlay has no call that switches one network off from code.

The package sends LevelPlay a custom segment property named `adsConsent`, with the value
`declined` or `granted`. Nothing is sent while there is no answer. **It has no effect
until you add this rule, once per app and platform:**

1. **Monetize > Segments > New Segment.** Add the condition *Custom property* `adsConsent`
   equals `declined`. Move the segment to the **top** of the list, because a player only
   ever belongs to the first segment that matches.
2. **Monetize > Mediation.** For each ad unit, duplicate every mediation group that serves
   players who can see the form, and choose the new segment in the copy.
3. In each copy, **deactivate the Meta instances**, bidding included (and Pangle, if you
   use it). Move the copies **above** the originals.
4. Check it on a device: decline in the form, then confirm in the LevelPlay test suite or
   the ad logs that Meta no longer fills.

Limits to know about:

- After a player changes the answer, the new value applies from the **next ad loaded**. An
  ad that was already loaded can still show once.
- LevelPlay does not document whether a network left out of a group is still initialised on
  the device.
- If your game sets its own segment data, call `ConsentSegment.SetGameSegment(segment)`
  instead of `LevelPlay.SetSegment(segment)`. A direct call replaces `adsConsent` and lets
  Meta back in. LevelPlay keeps five custom properties, and this one counts.

### iOS ATT

The package presents the iOS ATT prompt itself, right after the consent form and before
LevelPlay init. You do not need `requestAttAuthorization`; `useLocalConsent` implies it.
`NSUserTrackingUsageDescription` is injected at build time accordingly.

iOS only shows the ATT prompt while the app is active and silently drops a request
made while it is not (a system alert on screen, an incoming call, Control Center).
The package therefore keeps the request armed: it asks as soon as the app is active,
and again every time the app returns to active, until the user answers. If nothing is
answered within 90 seconds, init goes ahead without IDFA, and the prompt still appears
the next time the app becomes active.

### How the choices start

`Default Choices Ticked` is **on**, so both choices are pre-ticked on a first ask and
the user unticks what they do not want. This raises opt-in rates.

Be aware of what it costs where GDPR applies: Recital 32 states that silence,
pre-ticked boxes and inactivity do not constitute consent, and the CJEU confirmed it
in Planet49 (C-673/17). A pre-ticked box therefore does not establish valid consent in
the EEA/UK. If you ship there, either turn this off or pair it with
**Only Ask Where GDPR Applies** so the pre-ticked form is never the one EEA users see.

Re-opening the form always shows the user's real stored answer, never this default, so
changing the setting never rewrites a decision somebody already made.

### Re-asking when your policy or partners change

`Consent Policy Version` on the prefab (default `1`) is stamped onto every stored
answer, along with the UTC timestamp of when it was given. Bump the number whenever
the privacy policy or the set of ad partners changes and every existing answer stops
counting, so those users are asked again instead of silently carrying consent forward
to something they never saw. Read them back via
`AdsManager.Instance.LocalConsent.AnsweredAtUtc` and `.AnsweredPolicyVersion`.

### Asking only where GDPR applies

`Only Ask Where GDPR Applies` is **off** by default, meaning everyone is asked. Turn
it on and the prompt is limited to the EEA and UK, resolved from the user's **IP** on
the first launch that needs an answer. Outside those regions no prompt is shown and
**no GDPR signal is sent at all**, which lets each network apply its own regional
default rather than being told the user refused.

The IP is what a certified CMP uses for this decision, and it is the right signal: a
device's Region setting is something the user picks and says nothing about where they
are. On the machine this was tested on, the device region reported `US` while the IP
resolved to `PK`.

**Every failure path asks.** Timeout, no network, a blocked endpoint, a reply with no
country in it: all of them show the form. Asking someone who did not need it costs a
tap, whereas skipping someone who did is the actual exposure, so uncertainty is never
resolved silently.

`Geo Lookup Url` defaults to Cloudflare's trace endpoint because it needs no account
or API key and returns plain text. Point it at your own backend if you would rather
not depend on a third party. Clear it entirely and the check falls back to the device
Region setting, which is weaker and can fail to ask somebody who should have been
asked. `Geo Lookup Timeout Seconds` defaults to 3, since this sits in front of the
consent form on first launch.

### Turning the flow off

Turning **Show Consent Dialog** off skips the form and sends **no GDPR signal at
all**. It is not treated as a refusal: an answer has to be collected before anything is
pushed to the networks.

## Meta Audience Network

This applies with or without the consent form. If the Meta adapter is in your build,
the package sets Meta's `setAdvertiserTrackingEnabled` from the device's ATT status
before LevelPlay initializes. Meta requires the flag to be set pre-init and no
mediation adapter derives it from ATT for you, so the package owns it. It is
resolved dynamically at runtime, so it is a safe no-op on Android, in the Editor,
and in builds without the Meta adapter.

Scope worth knowing: Meta ignores this flag on **iOS 17+** with Audience Network SDK
6.15.0+, where it reads `ATTrackingManager` directly instead. The flag still matters
on iOS 14.5 to 16.x, which is why it is set. Do not remove it after observing that it
changes nothing on a modern device.

If the log says `Meta Audience Network not present` on a build that does include the
adapter, the class was dead-stripped: check that the Xcode project links with `-ObjC`.

The bootstrap Inspector has two Meta options. They appear only while LevelPlay's Meta
adapter is in the project:

- **Meta Mixed Audience** (off by default): turn it on only if the game is played by both
  children and adults.
- **Meta Limited Data Use** (on by default): sends Meta its Limited Data Use flag when a
  player declines the consent form, in any country, or opts out through
  `AdsManager.Instance.SetCcpaOptOut(true)`. The package names no country or state, so Meta
  works out the location itself. Meta documents the option only for people in the
  [US states it lists](https://developers.facebook.com/docs/marketing-apis/data-processing-options)
  and does not say what it does with the flag elsewhere.

If **Only Ask Where Gdpr Applies** is on, US players never see the consent form, so give
them a settings toggle that calls `SetCcpaOptOut`. The choice is remembered between
launches; read it back with `AdsManager.Instance.IsCcpaOptedOut`.

## Quick start

After importing, add `Assets/Autech/LevelPlay/Prefabs/LevelPlayBootstrap.prefab`
to your first scene and fill in your LevelPlay app keys / ad unit ids. See the
[README](README.md) for the full quick-start.

## AU-TECH updates

Use one installation method per game. Give developer and CI machines Git read access outside the project. Preserve game-owned settings and any local fixes before replacing an embedded copy. Select the installed Git package in Unity Package Manager and choose **Update** to fetch the current `stable` commit. Review the resolved hash, [test the game](TESTING.md) and commit `Packages/manifest.json` and `Packages/packages-lock.json` together. Restore both files and any coupled asset changes from the last tested revision to roll back.

Earlier imports can remain under `Assets/Samples/Autech LevelPlay Mediation`. The package ID and asset GUIDs are unchanged. Check for existing samples before importing from AU-TECH LevelPlay Mediation to avoid duplicate copies.
