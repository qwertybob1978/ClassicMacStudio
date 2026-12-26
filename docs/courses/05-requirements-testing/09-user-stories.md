# 9. User stories and acceptance criteria

## Goal

At the end you can write a story with criteria that decide whether it is done.

## Words you need

- **User story**: a short sentence of the form "As a ... I want ... so that ...".
- **Acceptance criteria**: the conditions that show the story is met.

## Explanation

A story is a promise to talk, not the whole specification.

> As a teacher I want the middle mark of my class, so that one very low mark does not spoil the picture.

A useful pattern for criteria is *Given ... when ... then ...*:

- Given marks 3, 9 and 1, when I type `=MEDIAN(A1:A3)`, then the cell shows 3.
- Given an absent pupil with the text "absent", when I compute the median, then the text is ignored.
- Given no marks at all, then the cell shows `#DIV/0!`.

## Follow along

Write a story and three criteria for "the Depot Shift editor warns about a level without a worker".

## Exercises

1. Is "as a developer I want to refactor" a user story? Discuss.
2. **Check:** can a person who did not write your criteria decide pass or fail?

## Common mistakes

- Criteria that describe the screen layout when the need is a result.

## Further reading

Mike Cohn, *User Stories Applied*. Check that you have a current edition.

## Solutions

[Solutions for chapter 9](solutions/09-user-stories.md).

[Previous chapter](08-writing-requirements.md) | [Course index](README.md) | [Next chapter](10-traceability.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
