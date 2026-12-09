# 04: Up to four courses per Claim

**What to build:** An Employee can list up to four courses on one Claim. The form starts with one course row and offers "Add course" and "Remove" for rows. "Add course" is hidden once four rows are shown. The Claim store itself refuses to save a Claim with more than four courses, so no route can get past the limit. Amounts left blank count as zero.

**Blocked by:** 02

**Status:** done

- [x] An Employee can add course rows up to four, and remove rows
- [x] "Add course" is hidden at four rows
- [x] Posting five courses is refused with a clear error and saves nothing
- [x] The Claim store refuses to save more than four courses
- [x] Blank fee and scholarship amounts are saved as zero
- [x] A Draft with several courses reopens with all of them shown
- [x] HTTP integration tests cover saving several courses and refusing a fifth

Spec: `.scratch/start-a-claim/spec.md`
