# AI lessons: Part C

1. AI-generated code must be verified. A suggestion is not proof that it works, so I used the real .NET test suite; the final local run passed all tests (37 of 37 at the time of the Part C report).
2. Requirements and system boundaries matter. A biller timeout must not be treated as a refusal: the adapter reports `Timeout`, and the payment lifecycle stays with Part A through the agreed interface.
3. Evidence matters when documenting technical work. I used real Git commit hashes and the file diff to identify the seven ElectroCo v2 files, and I generated the OpenAPI file and measured the coverage (78.80% for the biller source) instead of estimating them.
