# PartDrop roadmap

## Available now

Version 0.2.0 handles PowerPoint first. It shows which slides use each original embedded photo. Drag one photo out or use **Save selected**. The deck stays unchanged. Linked images are not fetched.

Version 0.2.0 moved the app to .NET 8, a long-term support release. It added unit tests, format and analyzer checks in CI, and a guard against parts that expand far beyond their stored size.

Version 0.2.1 changed the release shape. Each release now ships a Setup installer and a PortableApps.com portable package with SHA256SUMS.txt. The plain ZIP file is gone.

Version 0.2.2 fixes the portable package build. The 0.2.1 portable package did not ship. The release shape did not change.

## Next checks and formats

- Make PowerPoint photos easy to browse in groups by slide, including photos used on several slides. Verify drag out to Explorer and an editor, plus keyboard save. Each exported photo must match the original bytes.
- Next, bring the same pick-one workflow to saved email. List attachments separately and export only the one selected.
- Then try audio and subtitle tracks from videos. Show only tracks that exist; a video with no subtitles gets no subtitle action.

See [PowerPoint support and next formats](README.md).
