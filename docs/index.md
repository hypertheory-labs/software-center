# Software Center

A small app for a company's software center: managers add vendors, workers propose software for the
catalog, and managers approve it. It's built with [Wolverine](https://wolverinefx.io) and
[Marten](https://martendb.io), as a set of services that talk through messages.

It's also a place to try one idea: **people ask; they don't command.** When someone clicks "Add", the
app records what they asked for, another service decides, and the answer comes back when there is
one, in a moment or after the weekend. Every decision about it is recorded as a plan, with its
reasons, and this site is those plans beside the code.

## Where to start

- **You've come to review it:** [Start here, if you've come to review this](https://github.com/hypertheory-labs/software-center/blob/main/notes/start-here.md)
  has a ten-minute version and an hour's reading order, and the questions we'd most like answered.
- **You have a question about how something's done:** the docs are each a question somebody asked,
  with what each answer costs and what we did. [About these pages](https://hypertheory-labs.github.io/software-center/guides/readme/)
  says how they're written, and the [list of docs](https://hypertheory-labs.github.io/software-center/docs/) has them all.
- **You want to understand sign-in:** [How auth works here](https://hypertheory-labs.github.io/software-center/docs/auth/)
  walks a request from the login button to a service checking its token.
- **You want to know why the code is the way it is:** [the plans](https://hypertheory-labs.github.io/software-center/plans/),
  oldest first, or open any file and read what rests on it.
- **You want to run it:** the [README](https://github.com/hypertheory-labs/software-center#run-it) says how.

## How it fits together

```mermaid
flowchart LR
    browser["Browser (Angular)"] <--> bff["BFF: sign-in, intents, live updates"]
    bff <--> nats(["NATS JetStream"])
    bff -->|looks things up| vendors
    bff -->|the admin's page| people
    nats <--> vendors["VendorManagement"]
    nats <--> catalog["Catalog"]
    nats <--> people["People"]
    vendors --> payables["Accounts Payable (a fake)"]
```

The browser only ever talks to the BFF. The BFF turns a click into an intent, a message on NATS, and
the service that owns the decision answers on NATS too; the BFF passes the answer to the browser as a
live update, over server-sent events. Each service has its own Postgres database and shares no tables;
besides messages, the BFF looks a few things up from VendorManagement and People directly.
[How the services talk](https://github.com/hypertheory-labs/software-center/blob/main/notes/services.md)
follows one request all the way through.
