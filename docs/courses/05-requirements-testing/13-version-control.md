# 13. Version control, review and coding standards

## Goal

At the end you can make a small commit that another person can review.

## Words you need

- **Version control**: a tool that keeps every version of files; here **git**.
- **Commit**: one saved step with a message.
- **Review**: another person reads the change before it is accepted.

## Explanation

A good commit does one thing, builds, and says **why** in its message. The course 1 [coding standard](../../coding-standard.md)
gives rules for C in this repository, so that review can look at meaning and not at spaces. A team also agrees rules for every
change, such as keeping the manuals current.

## Follow along

In your project folder run `git init`, then commit the unchanged project. After each step of this course, commit again.
Read your own change with `git diff` before each commit.

## Exercises

1. Write the commit message for `MEDIAN`.
2. List five review questions for this change.

## Common mistakes

- One large commit "various changes".

## Solutions

[Solutions for chapter 13](solutions/13-version-control.md).

[Previous chapter](12-estimating-risk.md) | [Course index](README.md) | [Next chapter](14-testing-principles.md)

---

*You may reuse this material if you credit the author, Maarten Roest. See the [licence](../LICENSE.md).*
