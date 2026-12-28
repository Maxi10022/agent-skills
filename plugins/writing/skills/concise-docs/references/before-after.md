# Before and after

The first three are real: an agent's text, the maintainer's objection, and what it became. The fourth is from a cleanup
of the same docs. The project is translated into a fictional one, a lending app for libraries. The last three were
written for this page.

## 1. A config comment that explains the project

The objection: "it's just too much and AI written".

```yaml
# What Lendwell needs beside it on a developer's machine: `docker compose up -d`, then start the project Lendwell.
# `docker compose down -v` removes it all, the data too. Never for a server: the passwords are public and Lendwell
# itself isn't here. For that see docker-compose.production.yml and docs/operations.md.
```

```yaml
# Development only
```

Whoever opens the file sees which services it has. How to start and remove them stands on the development page.

## 2. A README that opens with its own insides

The objection: a user doesn't care about the infrastructure, and each point should fit on one line.

> Lendwell manages the loans of a library, and it reminds its readers. It is a self-hosted replacement for paper cards:
> one ASP.NET Core application with Postgres and a mail server beside it.
>
> - **Lend** a book, a magazine or a device by barcode, by title, from a list or in bulk. It can check holds, limits and
>   open fines first.
> - **Watch and configure** it in a dashboard, behind a local admin account, any OpenID Connect provider, or both. The
>   local admin can turn on two-factor sign-in.

> Lendwell is an open-source lending system you host yourself. It keeps track of loans and reminds readers before a book
> is due.
>
> - **Lend** books, magazines and devices by barcode.
> - **See and control** all of it in a dashboard.

The details aren't lost. They stand on the page of the feature, where somebody looks for them.

## 3. A table where every row starts the same

The objection: "I mean yes but also why like this."

| Page | Read it when |
|---|---|
| Configuration | you look for a setting |
| Operations | you upgrade, back up or troubleshoot it |
| Development | you build, run and test it on your machine |

| Page | What's in it |
|---|---|
| Configuration | Every setting and its default |
| Operations | Upgrades, backups and troubleshooting |
| Development | Building, running and testing it locally |

Each row now starts with the words that set it apart, so the eye finds the right one.

## 4. A trap note that tells the investigation

> - A scanner sends a barcode again by itself, a return too, when a connection it used before breaks off without an
>   answer. So the gateway answers a broken return itself over http, and `ScanHook` ends the scanner's sessions before a
>   return goes out over https, in a batch with returns alone: a desk's other sessions end with them.

> - Scanners resend a barcode, returns too, when a reused connection breaks. The gateway answers a broken return itself,
>   and `ScanHook` ends the scanner's sessions before one goes out over https.

What bites, and what the code does about it. The exact conditions are in the code the note lies beside.

## 5. Too short

> An import is a message. Rename the type. Queued imports are gone.

> An import runs as a queued message, and the queue stores the name of its type. If you rename the type, imports that
> are still waiting can't be read any more.

Fewer words aren't the goal. The first version makes the reader work out how its three sentences belong together.

## 6. History instead of state

> Since the move to the new scheduler, reminders are no longer sent by the nightly job but are now handled per loan.

> Each loan sends its own reminder, three days before the book is due.

## 7. A label on everything

> **Status:** Done.
> **Change:** The export is faster.
> **Reason:** It read each loan on its own.
> **Impact:** 40 s became 2 s.
> **Risk:** None known.
> **Next step:** Your review.

> The export takes 2 seconds instead of 40, because it reads all loans in one query. It's ready for your review.
