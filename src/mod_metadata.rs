//! Flat scalar fields in ONI mod.yaml and mod_info.yaml files.

use anyhow::{Context, Result, ensure};

fn values<'a>(yaml: &'a str, key: &'a str) -> impl Iterator<Item = String> + 'a {
    yaml.trim_start_matches('\u{feff}')
        .lines()
        .filter_map(move |line| {
            let (candidate, value) = split_yaml_mapping(line)?;
            (candidate.trim() == key).then(|| parse_yaml_scalar(value))
        })
}

pub(crate) fn yaml_value(yaml: &str, key: &str) -> Option<String> {
    values(yaml, key)
        .next()
        .filter(|value| !value.trim().is_empty())
}

/// Source, archive and installed metadata must identify the same single mod.
pub(crate) fn static_id(yaml: &str) -> Result<String> {
    let mut ids = values(yaml, "staticID");
    let id = ids
        .next()
        .filter(|id| !id.trim().is_empty())
        .context("mod.yaml 缺少 staticID")?;
    ensure!(ids.next().is_none(), "mod.yaml 包含多个 staticID");
    Ok(id)
}

/// Split one simple YAML mapping without mistaking a colon inside a quoted key
/// for the key/value separator. The generated mod metadata is flat, so a full
/// YAML dependency would be unnecessary here.
fn split_yaml_mapping(line: &str) -> Option<(&str, &str)> {
    let line = line.trim();
    if line.is_empty() || line.starts_with('#') {
        return None;
    }

    let mut quote = None;
    let mut escaped = false;
    for (index, character) in line.char_indices() {
        match quote {
            Some('"') => {
                if escaped {
                    escaped = false;
                } else if character == '\\' {
                    escaped = true;
                } else if character == '"' {
                    quote = None;
                }
            }
            Some('\'') => {
                if character == '\'' {
                    quote = None;
                }
            }
            None => match character {
                '"' | '\'' => quote = Some(character),
                ':' => {
                    return Some((&line[..index], &line[index + character.len_utf8()..]));
                }
                _ => {}
            },
            _ => unreachable!("yaml quote state only contains YAML quote characters"),
        }
    }
    None
}

fn parse_yaml_scalar(value: &str) -> String {
    let value = strip_yaml_comment(value).trim();
    let bytes = value.as_bytes();
    if bytes.len() >= 2 && bytes.first() == Some(&b'"') && bytes.last() == Some(&b'"') {
        return serde_json::from_str(value)
            .unwrap_or_else(|_| value[1..value.len() - 1].to_string());
    }
    if bytes.len() >= 2 && bytes.first() == Some(&b'\'') && bytes.last() == Some(&b'\'') {
        return value[1..value.len() - 1].replace("''", "'");
    }
    value.to_string()
}

fn strip_yaml_comment(value: &str) -> &str {
    let first_non_whitespace = value
        .char_indices()
        .find_map(|(index, character)| (!character.is_whitespace()).then_some((index, character)));
    let quote = first_non_whitespace.and_then(|(index, character)| {
        matches!(character, '"' | '\'').then_some((index, character))
    });

    let mut chars = value.char_indices().peekable();
    let mut in_quote = false;
    let mut escaped = false;
    let mut preceded_by_whitespace = true;
    while let Some((index, character)) = chars.next() {
        if quote.is_some_and(|(quote_index, _)| quote_index == index) {
            in_quote = true;
            preceded_by_whitespace = false;
            continue;
        }

        if in_quote {
            match quote.map(|(_, character)| character) {
                Some('"') => {
                    if escaped {
                        escaped = false;
                    } else if character == '\\' {
                        escaped = true;
                    } else if character == '"' {
                        in_quote = false;
                    }
                }
                Some('\'') if character == '\'' => {
                    if chars.peek().is_some_and(|(_, next)| *next == '\'') {
                        chars.next();
                    } else {
                        in_quote = false;
                    }
                }
                _ => {}
            }
        } else if character == '#' && preceded_by_whitespace {
            return value[..index].trim_end();
        }
        preceded_by_whitespace = character.is_whitespace();
    }
    value
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn yaml_value_preserves_colons_and_quoted_comments() {
        let yaml = r#"
            title: "CycleTrim: Experimental"
            description: 'Keep colon: and # hash'
            version: 1.2.3 # release version
        "#;

        assert_eq!(
            yaml_value(yaml, "title").as_deref(),
            Some("CycleTrim: Experimental")
        );
        assert_eq!(
            yaml_value(yaml, "description").as_deref(),
            Some("Keep colon: and # hash")
        );
        assert_eq!(yaml_value(yaml, "version").as_deref(), Some("1.2.3"));
        assert_eq!(
            yaml_value("title: Bob's Mod # release note", "title").as_deref(),
            Some("Bob's Mod")
        );
        assert_eq!(
            yaml_value("title: 'Bob''s # Mod' # release note", "title").as_deref(),
            Some("Bob's # Mod")
        );
    }

    #[test]
    fn static_id_accepts_bom_and_comments_but_rejects_ambiguous_identity() {
        let yaml = "\u{feff}staticID: 'test.Alpha' # installed mod";
        assert_eq!(static_id(yaml).unwrap(), "test.Alpha");
        assert_eq!(static_id("staticID: test.Alpha#1").unwrap(), "test.Alpha#1");
        for bad in [
            "# staticID: test.Alpha",
            "staticID: # no value",
            "staticID: '   '",
            "staticID: test.Alpha\nstaticID: test.Beta",
        ] {
            assert!(static_id(bad).is_err(), "{bad}");
        }
    }
}
