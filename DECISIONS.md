# Week 9 decisions (D1–D8)

> Authorship: the measurements, screenshots and choices below are from my own phone and lab VM. The wording of the
> explanations was drafted with an AI tool and arranged into this format with Claude; see the AI usage note in the
> README. Raw measurements: [docs/week9/measurements-phone-20261228.csv](docs/week9/measurements-phone-20261228.csv)
> (exported from the app's Settings > Measurements).

Device: my Android phone, app build with sample data (see README, "Phone build used for the screenshots and
measurements"). Windows: my lab VM.

## D1 – Barcode library

**Options considered:** ZXing.Net.Maui (with ZXing for label generation) and BarcodeScanning.Native.Maui + QRCoder.
I only tried ZXing. ZXing was easy to integrate with our .NET project, open-source, and supports both QR codes and
traditional barcodes, for scanning and for drawing the UC4 label.

**Measurements** (room light, label shown on the laptop screen):

| Label | Attempt | Decode time |
|---|---|---|
| QR APX-20260005 (laptop screen) | 1 | 13.88 s |
| QR APX-20260005 (laptop screen) | 2 | 0.93 s |
| QR APX-20260005 (laptop screen) | 3 | 2.34 s |
| QR, first read after opening the scanner (5 labels) | – | 0.32 – 0.66 s |
| Code 128 APX-20260004 (laptop screen) | 4 reads | 3.09 / 4.41 / 7.87 / 3.12 s |
| Label on paper | – | not tested |
| Windows | – | no camera scanning; manual entry |

The decode time is measured from opening the scanner (or "Scan again") until a code is read, so it includes the time
to aim the phone. QR scanning was fast and worked smoothly. The long barcode needed better positioning and focus
than the QR code. Scanning from the laptop screen worked, although sometimes I needed a few attempts.

Evidence: docs/week9/phone-d1-measurements-log-1.jpg, phone-uc1-scan-found.jpg, phone-uc1-scan-unknown.jpg,
phone-uc1-scan-not-tracking.jpg, windows-fallback-uc1-scanner-manual-entry.png.

**Choice:** ZXing.Net.Maui. It is simple to integrate and covers what the app needs: QR and Code 128 scanning on
Android, and QR / Code 128 label images on Android and Windows.

**Trade-off:** scanning depends on image quality, light, barcode size and camera focus, and long barcodes are slower
than QR codes. ZXing.Net.Maui has no camera scanning on Windows, so Windows uses manual entry.

**With more time:** try BarcodeScanning.Native.Maui for comparison, test printed shipping labels, and test other
devices and barcode formats.

## D2 – Photo quality vs size

**Options considered:** full-size camera photo, or a resized photo (max 1600 px, 1024 px or 640 px) with a JPEG
quality setting.

**Measurements** (same object, same place and light):

| Photo setting | File size |
|---|---|
| Full size (camera), quality 80 | 470 KB |
| Max 1600 px, quality 80 | 122 KB |
| Other intake photos at max 1600 px, quality 80 | 41, 59, 106, 119 KB |

Evidence: docs/week9/phone-d2-photo-sizes.jpg.

**Choice:** max 1600 px, JPEG quality 80. It balances image quality and storage: the full-size photo was almost four
times bigger, while 1600 px is enough to read a label and see visible damage when the photo is in focus.

**Storage and deletion:** photos are kept in the app's private folder on the phone
(`AppDataDirectory/intake-photos`), away from other apps. The API has no photo upload, so the photo stays on the phone
with the intake record. A retake deletes the old file, "Remove" deletes it, and photos older than 30 days are deleted
when the app starts (Settings: "Delete photos after 30 days").

**Trade-off:** very small text, minor scratches or tiny damage can be harder to see because detail is lost when
resizing.

**With more time:** test 1600 px, 2000 px and full size with real shipping labels and damaged packages, compare JPEG
with WebP, and upload important photos if the API gets a photo endpoint.

## D3 – GPS accuracy vs speed

**Options considered:** Medium or High accuracy; the timeout; using the last known location when there is no fix.

**Measurements** (indoors, "Mark received here"):

| Accuracy | Where | Time to fix | Reported accuracy |
|---|---|---|---|
| High | indoors | 1.4 s | ±14 m |
| High | indoors | 2.5 s | ±18 m |
| High | indoors | 1.2 s | ±20 m |
| Medium (3 tries) and High (4 tries) | indoors | 0.0 – 0.1 s | ±100 m |
| Medium and High | outdoors | not measured | – |

The 0.0–0.1 s readings with ±100 m came back instantly when I tapped quickly: Android returned a position it already
had (a network position), not a new GPS fix. The app now also records how old each reading is, to tell these apart.

Evidence: docs/week9/phone-uc2-intake-location.jpg, phone-evidence-intake-location.jpg, measurements CSV.

**Choice:** High accuracy, 10 s timeout, last known location off. This is a logistics app where the location confirms
where a parcel was received, so the more precise reading matters more than a little extra time or battery. 10 seconds
gives the phone time to get a fix without leaving the user waiting; if there is no fix the app shows "No location
within 10 seconds. Move near a window or outdoors and try again." and the user can retry. The last known location is
off so an old position is never saved as the place where the parcel was received; it can be turned on in Settings,
and then it is recorded as "last known location used" with its age.

**Trade-off:** High can take longer and use more battery than Medium.

**With more time:** measure Medium and High outdoors and indoors with fresh fixes (waiting between tries), and show the
age of the reading on the intake page.

## D4 – Permission timing and denial

**Options considered:** ask for camera and location when the app starts, or at the moment a feature needs them.

**Observations:**

| Permission | When it is asked | Refused once | Refused permanently |
|---|---|---|---|
| Camera | when the scanner opens or the first photo is taken | "The camera needs your permission. You said no, so this step can't be done. Tap the button again to be asked once more, or open settings to allow it." + **Open settings**; manual entry still works | "The camera permission is turned off for ApexPost Branch, and the system won't ask again. Open settings > Permissions to allow it." + **Open settings** |
| Location | on "Mark received here" or in the branch finder | message + **Open settings**; the intake can be saved without a location, the branch finder can use a chosen city | message + **Open settings** |

Evidence: docs/week9/android-light-permission-camera-request.png, android-light-permission-camera-denied.png,
android-light-permission-camera-denied-permanently.png, android-dark-permission-location-request.png,
android-dark-permission-location-denied.png, android-dark-permission-location-denied-permanently.png.

**Choice:** ask at the moment the feature is used. Users understand why the permission is needed, we don't ask for
anything they never use, and the rest of the app keeps working without it.

**Trade-off:** the first scan or photo is interrupted by the system dialog. After a permanent refusal Android will not
show the dialog again, so the app can only send the user to Settings.

**With more time:** show a short explanation before the system dialog the first time.

## D5 – CSV import on errors

**Options considered:** stop at the first row the API rejects, or continue and report every row; how many rows to
allow.

**Test with samples/shipments.csv (14 rows):**

| Result | Rows |
|---|---|
| Invalid on the device, not sent (7-digit tracking number, weight "two kg", empty name, duplicate of line 2 in the file, only 3 columns) | 5 |
| Valid, sent to the API | 9 |
| Created (201) | 6 |
| 400 – phone not in E.164 format | 1 |
| 400 – weight above the API's 70 kg limit | 1 |
| 409 – tracking number APX-74307878 already exists | 1 |

Evidence: docs/week9/android-dark-uc5-csv-preview-valid.png, android-dark-uc5-csv-preview-invalid.png,
android-dark-uc5-csv-import-progress.png, android-dark-uc5-csv-result-400.png, android-dark-uc5-csv-result-409.png,
windows-uc5-csv-picked-with-file-picker.png.

**Choice:** continue. A file can have many rows, and stopping at the first bad row would block all the valid ones.
Valid rows are created, each rejected row shows the API's reason (400 or 409), and the user can fix only those rows.
Duplicates inside the file are caught on the device; a tracking number that already exists comes back as 409 and is
shown against its row. "Stop at the first row the API rejects" is available in Settings. Maximum 200 rows per file.

**Trade-off:** a file with many errors creates part of the shipments, so the user has to fix and re-import the
rejected rows. Rows are sent one by one, so a large file takes longer.

**With more time:** export the rejected rows to a new CSV for correction, and split larger files into batches.

## D6 – Pass the object or pass an ID

| Navigation | What is passed | Why |
|---|---|---|
| Dispatch bag → bag summary (`bag-summary`) | the whole `DispatchBag` object (items, start and end time, duplicates rejected) with `ShellNavigationQueryParameters` | the bag only exists on the device; the summary can show it at once without another API call |
| Anywhere → shipment details (`shipment-details?trackingNumber=`) | only the tracking number | shipment details change (status, scans), so the details page loads the latest data from the API |
| Scanner → previous page (`..`) | the scanned value (and the bag count) | the scanner page is reused for find, intake and bag, and returns its result |

**Choice:** pass the object when the data is complete and only on the device; pass the ID when the server data can
change.

**Trade-off:** passing the ID costs one API call each time details open; the bag object is a snapshot and is not
updated after the summary opens.

**With more time:** cache shipment details for a short time to avoid reloading when going back and forth.

## D7 – Dispatch bag rules

| Rule | Behaviour |
|---|---|
| Bag limit | 20 by default (Settings); the scanner shows "3 / 20 in bag" |
| At the limit | the scan is refused: "The bag is full (20 parcels). Close it and start a new one." |
| Unknown tracking number | rejected (checked against the shipments), with a message |
| Duplicate | rejected: "APX-20260002 is already in this bag." + red flash + vibration; the count does not change and the summary counts rejected duplicates |

Evidence: docs/week9/phone-uc3-bag-camera.jpg, phone-uc3-bag-duplicate.jpg, android-dark-uc3-bag-items.png,
android-dark-uc3-bag-duplicate-rejected.png, android-dark-uc3-bag-unknown-rejected.png, android-dark-uc3-bag-summary.png.

**Choice:** limit 20, reject unknown and duplicate parcels. 20 keeps bags a manageable size to handle and check. Only
parcels that exist in the system are accepted; otherwise the bag could contain parcels that cannot be tracked.

**Trade-off:** a real parcel whose shipment was not created yet cannot go in the bag until it is created.

**With more time:** a "flag for review" option for unknown parcels instead of only rejecting them.

## D8 – Windows fallback

| Device feature | On Windows (my lab VM) | Evidence |
|---|---|---|
| Scanner (UC1, UC3) | "Camera scanning is not available on Windows"; the tracking number is typed | windows-fallback-uc1-scanner-manual-entry.png |
| Camera photo (UC2) | "Take photo" opens the Windows camera; with no webcam ("We can't find your camera"), **Choose photo file** picks an image file | windows-fallback-uc2-photo-file-picker.png, windows-fallback-uc2-photo-chosen-from-file.png |
| GPS (UC2, UC6) | Windows location gives a coarse position (±7985 m on my VM); the branch finder can sort from a chosen city | windows-fallback-uc2-location-coarse.png, windows-fallback-uc6-location-coarse.png, windows-fallback-uc6-choose-city.png |
| Files (UC5, UC7) | work the same with the Windows file dialogs | windows-uc5-csv-picked-with-file-picker.png |

Vibration is not available on Windows; the colour flash is still shown.

**Choice:** every feature has a working alternative on Windows instead of crashing, so a branch PC can still find
parcels, receive them with a photo file, import CSV files and export the report.

**Trade-off:** it is not the same experience as a phone with a camera and GPS: no live scanning and only a coarse
location.

**With more time:** support a USB barcode scanner (it types like a keyboard into the manual entry box) and a webcam
scanner on Windows.
