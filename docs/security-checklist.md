# Security checklist

Security points of this project: a spec turns those that apply into ACs, and a build checks its diff against each.

- When reading a file under a configured folder, refuse a symlink in every path part, not only the last one, and check the result stays inside that folder.
