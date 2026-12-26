# Sample import file (UC5)

`shipments.csv` has 14 data rows that show every result the import can give:

| Lines | What happens | Why |
|---|---|---|
| 2-7 | Created (201) | valid rows with new tracking numbers |
| 8 | 409 Conflict | `APX-10000001` already exists (if it doesn't exist in your database, create it first or put any existing tracking number here) |
| 9 | 400 from the API | phone `98765 43210` is not in E.164 format |
| 10 | 400 from the API | weight 95 kg is above the API's 70 kg limit |
| 11 | Invalid on the device | tracking number has 7 digits |
| 12 | Invalid on the device | weight `two kg` is not a number |
| 13 | Invalid on the device | recipient name is empty |
| 14 | Invalid on the device | duplicate of line 2 in the same file |
| 15 | Invalid on the device | only 3 of 6 columns |

After a first import, lines 2-7 exist, so a second import of the same file gives 409 for them as well.
Copy it to a phone with `adb push samples/shipments.csv /sdcard/Download/`.
