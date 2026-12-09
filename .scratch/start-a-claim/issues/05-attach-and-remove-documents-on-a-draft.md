# 05: Attach and remove documents on a Draft

**What to build:** An Employee attaches supporting documents to a Draft. The form has upload fields for Proof of payment and Completion records, says that PDF, JPG and PNG files under 10 MB are accepted, and uploads with Save draft. Bad files give a clear inline error: wrong type, too large, or more than five documents of one type on the Claim. The rest of the Draft is still saved. The edit form lists the documents attached so far, and the Employee can remove any of them while the Claim is a Draft, which also deletes the stored file.

**Blocked by:** 03

**Status:** ready-for-agent

- [x] The form has separate upload fields for Proof of payment and Completion record, and states the accepted types and size
- [x] Files uploaded with Save draft are attached to the Draft and listed on its edit form
- [x] A file that is not PDF, JPG or PNG gives an inline error and is not attached
- [x] A file of 10 MB or more gives an inline error and is not attached
- [x] A sixth document of one type gives an inline error, and the Claim store enforces the limit
- [x] An Employee can remove an attached document from a Draft; it disappears from the list and can no longer be downloaded
- [x] Removing a document from a Claim that is not a Draft is refused
- [x] HTTP integration tests cover each of these

Spec: `.scratch/start-a-claim/spec.md`
