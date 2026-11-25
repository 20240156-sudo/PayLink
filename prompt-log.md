# PayLink – AI Prompt Log

| Date | Author | Stage | Tool and Model | Prompt | Summary of Answer | Verdict and Why |
|---|---|---|---|---|---|---|
| 2026-11-24 | Shrouk Hany | Requirements Analysis | ChatGPT – GPT-6 | Initial prompt requesting assistance with the requirements analysis. | Initial AI answer. | **Fixed** – The answer included unrelated functional requirements, redundant information, and unnecessary details. |
| 2026-11-24 | Shrouk Hany | Requirements Analysis | ChatGPT – GPT-6 | Improved prompt with clearer instructions and scope. | Improved AI answer based on the revised prompt. | **Accepted** – The answer was reviewed and accepted after checking its relevance and accuracy. |
| 2026-11-24 | Aseel Mohammed | Requirements Analysis | Claude AI | I'm working on an Advanced Software Engineering university assignment, and I'm responsible for Requirement P1. My part includes four sections:

Problem Summary

Stakeholders

Ambiguities List + Decisions

User Stories FR-1 to FR-16

I'll share the assignment description and the relevant supporting files from Google Classroom. I need your help completing my part based on these materials.

Please follow the university's instructions carefully and focus only on my assigned sections.

Before you start writing

First, go through the assignment description and all the supporting files. Take the time to understand the project, its purpose, scope, and requirements.

Pay attention to any specific instructions, templates, formats, or examples provided for Requirement P1. Use the project documents as your main reference rather than making assumptions based on general knowledge.

If something important is missing or unclear, let me know before proceeding. If I haven't uploaded a necessary file, tell me exactly which one you need.

1. Problem Summary

Write a clear summary explaining what problem the project is trying to solve.

Make sure it covers:

What the current problem or situation is.

Why a solution is needed.

What the proposed system is intended to do.

The system's main purpose, scope, and objectives.

Keep it focused and consistent with the project description. Don't add problems or features that aren't mentioned in the provided materials.

2. Stakeholders

Identify the people or groups involved in or affected by the system.

For each stakeholder, explain their role, how they interact with the system, and what they expect from it, as far as the documentation tells us.

If you identify a stakeholder based on your understanding of the project rather than an explicit mention in the documents, make that clear. Don't invent people, organizations, or responsibilities.

3. Ambiguities List + Decisions

Go through the project description and identify anything that is unclear, incomplete, missing, or conflicting.

For each ambiguity, include:

An ID, if required by the assignment.

What exactly is unclear.

Why it needs clarification.

Possible interpretations, where relevant.

The proposed decision or resolution.

A brief explanation of why that decision makes sense.

Be careful not to treat assumptions as confirmed requirements. If the documents don't provide enough information to make a reasonable decision, leave it as something that needs clarification rather than guessing.

4. User Stories FR-1 to FR-16

Prepare exactly 16 user stories, covering FR-1 through FR-16.

Follow the format required by the assignment. Each story should clearly explain who the user is, what they want the system to do, and why they need that functionality.

If the assignment doesn't provide a specific format, use:

"As a [type of user], I want [some functionality], so that [some benefit]."

Make sure the stories:

Describe actual functionality from the project documentation.

Are clear, specific, and easy to understand.

Can be tested.

Don't repeat or overlap unnecessarily.

Match the identified stakeholders and the overall project scope.

Don't create extra features just to reach 16 stories. Use the actual project requirements. If there isn't enough information to write a particular story properly, point that out.

A few important things to keep in mind

Work only on my assigned Requirement P1. Don't complete other team members' sections.

Don't add extra sections or deliverables that weren't requested.

Don't introduce features outside the project's scope.

Don't make up technical or business requirements.

Use the terminology and format from the assignment.

Write in clear, natural, formal English without making it unnecessarily complicated.

Keep all four sections consistent with each other.

Clearly separate what the project documents actually say from any proposed decisions or assumptions.

Before you finish

Please review the completed work and make sure that:

The problem summary accurately reflects the project.

All relevant stakeholders are included.

Unclear or conflicting requirements are properly documented.

Proposed decisions are reasonable and clearly distinguished from confirmed requirements.

There are exactly 16 user stories, from FR-1 to FR-16.

Every story describes a functional requirement.

The stories match the project scope and stakeholders.

The university's instructions and formatting requirements have been followed.

Nothing has been added without support from the provided materials.

How I'd like you to approach this

Start by reviewing the assignment and the supporting files. Don't jump straight into writing.

If you need more information, ask me. Once everything is clear, prepare the complete Requirement P1, organized into these four sections:

Problem Summary

Stakeholders

Ambiguities List + Decisions

User Stories FR-1 to FR-16

My main goal is to submit work that is accurate, complete, and consistent with the actual assignment. I'd rather you point out missing information than make assumptions or add things that aren't in the project. | **Fixed** – The answer included ambiguities from functional requirements outside my assigned scope, repeated information, and unnecessary details. It needed to focus strictly on my assigned requirements. |
| 2026-11-24 | Aseel Mohammed | Requirements Analysis | Claude AI | Refine the previous answer by removing unrelated requirements and redundant information and keeping the content focused on my assigned P1 sections. | Revised the ambiguity list, clarified questions and proposed decisions, distinguished assumptions from confirmed requirements, and limited the content to FR-1–FR-16. | **Accepted** – The revised answer followed my assigned scope, removed unrelated content and redundancies, and remained consistent with the project brief. |

| 2026-11-23 | Habiba Abohamda | DevOps – Docker Configuration | ChatGPT – GPT-6 | I am responsible for the DevOps part of the PayLink project. We are developing an ASP.NET Core Web API backend. Help me Dockerize the application and configure Docker Compose to run the application with a database. Provide the necessary Docker configuration files and commands to run the project. | The AI provided an initial Docker configuration. However, the answer was too general and did not explicitly address all the project's environment requirements, including database configuration, container communication, environment variables, and persistent storage. | **Fixed** – The initial prompt was not sufficiently specific about the technology stack and Docker requirements. It needed clearer constraints to generate a configuration that matched our actual project environment. |
| 2026-11-23 | Habiba Abohamda | DevOps – Docker Configuration | ChatGPT – GPT-6 | Act as a Senior DevOps Engineer. We are building PayLink using ASP.NET Core Web API with .NET 10 and PostgreSQL 17. Generate a Dockerfile and docker-compose.yml that run the API and database in separate containers. Requirements: expose the API on host port 5087, configure PostgreSQL using environment variables from a .env file, use Docker Compose networking for API-to-database communication, configure persistent database storage, and add a PostgreSQL health check. Provide the complete configuration files and the commands needed to build, start, and verify both services. Ensure the solution matches the existing project structure and avoids hardcoded credentials. | The improved answer provided Docker configuration tailored to the actual PayLink technology stack. The configuration was implemented and tested successfully. Both containers started, PostgreSQL reported healthy, and the API was accessible through port 5087. | **Accepted** – The improved prompt provided clear technical constraints and produced a configuration that was successfully tested in the local development environment. |

