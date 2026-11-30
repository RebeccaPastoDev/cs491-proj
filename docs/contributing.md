# How to Contribute to Documentation

This section provides guidelines for future developers who need to update, maintain, or expand the Lunar Rover project documentation. All contributors should follow these guidelines to keep the documentation organized, accurate, and easy to navigate.

## 1. Locate the Documentation

Project documentation is maintained in the `docs/` directory of the GitHub repository.

The documentation is organized into sections based on the different project components, including:

- Software
- Unity Digital Twin
- Unity VR
- Rover UI
- A* Pathfinding
- Rover Integration

Before creating a new page, check whether a relevant documentation page already exists.

## 2. Editing Existing Documentation

To update an existing documentation page:

1. Open the project repository.
2. Navigate to the appropriate Markdown (`.md`) file inside the `docs/` directory.
3. Edit the file using a Markdown-compatible editor, such as Visual Studio Code.
4. Keep the information accurate and consistent with the latest project implementation.
5. Save your changes.

When updating documentation, make sure to:
- Use clear headings and organized sections.
- Explain the purpose and functionality of scripts, components, and systems.
- Include relevant code snippets, diagrams, or screenshots when helpful.
- Update outdated instructions or information.
- Use consistent terminology throughout the documentation.

## 3. Adding New Documentation Pages

When documenting a new feature, subsystem, or development process:

1. Create a new Markdown (`.md`) file in the appropriate documentation folder.
2. Give the file a descriptive name that reflects its contents.
3. Organize the information using Markdown headings.
4. Include an overview, implementation details, relevant scripts, and instructions when applicable.
5. Add the new page to the documentation navigation configuration (`mkdocs.yml`) so it appears in the documentation website.

Avoid creating duplicate pages or placing documentation in unrelated folders.

## 4. Submitting Documentation Changes

Documentation updates should be committed and pushed to the GitHub repository so other team members can access them.

From the project repository, use the following Git commands:

```bash
# Check the current branch and modified files
git status

# Stage documentation changes
git add docs/

# Commit your changes
git commit -m "Update project documentation"

# Push changes to GitHub
git push origin docs
```

If working on a separate development branch, follow the team's established branch and pull request workflow before merging changes into the documentation branch.

## 5. Documentation Maintenance Guidelines

Future teams should maintain the documentation as the project evolves.

- Keep all documentation consistent with the actual implementation.
- Update relevant pages whenever scripts, interfaces, or system architecture change.
- Remove outdated instructions and references.
- Make sure navigation links point to the correct Markdown files.
- Document important configuration steps and dependencies.
- Write instructions clearly enough that a new developer can understand and continue the project without relying on previous team members.

**Important:** The documentation should serve as a long-term technical reference for future developers, not simply as a record of development progress.