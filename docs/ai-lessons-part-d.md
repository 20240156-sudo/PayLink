# AI lessons: Part D

1. A review of an uploaded snapshot reported modules as missing when they were on unmerged branches, so check the branches, not only the files.
2. Generated code needed a real run: the RabbitMQ flow was tried against a broker, and the first local `curl` failed until the files and configuration were in place.
3. AI code left known gaps (no outbox, in-memory reports, placeholder payment source) that must be stated, not presented as finished.
