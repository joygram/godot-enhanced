/**************************************************************************/
/*  gdscript_ast.cpp                                                      */
/**************************************************************************/
/* godot-enhanced: typed GDScript syntax tree as JSON (patches/gdscript-ast.md) */
/**************************************************************************/

#include "gdscript_ast.h"

#ifdef TOOLS_ENABLED

#include "gdscript.h"
#include "gdscript_cache.h"
#include "gdscript_parser.h"

#include "core/io/json.h"
#include "core/object/class_db.h"
#include "core/variant/variant_parser.h"

namespace {

using P = GDScriptParser;

class Dumper {
	Array types;
	HashMap<String, int> type_ids;

	static Dictionary value_of(const Variant &p_value) {
		Dictionary out;
		out["type"] = Variant::get_type_name(p_value.get_type());
		switch (p_value.get_type()) {
			case Variant::OBJECT: {
				const Resource *resource = Object::cast_to<Resource>(p_value.get_validated_object());
				out["value"] = resource ? resource->get_path() : String();
			} break;
			case Variant::STRING:
			case Variant::STRING_NAME:
			case Variant::NODE_PATH:
				out["value"] = String(p_value);
				break;
			case Variant::FLOAT:
				// VariantWriter shortens values that fit a 32-bit float (4294967296.0 -> 4.2949673e+09).
				out["value"] = String::num_scientific(double(p_value));
				break;
			default: {
				String text;
				VariantWriter::write_to_string(p_value, text, false);
				out["value"] = text;
			}
		}
		return out;
	}

	int type_id(const P::DataType &p_type) {
		Dictionary out;
		static const char *kinds[] = { "builtin", "native", "script", "class", "enum", "variant", "variant", "variant" };
		out["kind"] = kinds[p_type.kind];
		out["hard"] = p_type.is_hard_type();
		if (p_type.is_meta_type) {
			out["meta"] = true;
		}
		if (p_type.is_coroutine) {
			out["coroutine"] = true;
		}
		switch (p_type.kind) {
			case P::DataType::BUILTIN:
				out["name"] = Variant::get_type_name(p_type.builtin_type);
				break;
			case P::DataType::NATIVE:
				out["name"] = String(p_type.native_type);
				break;
			case P::DataType::SCRIPT:
				out["name"] = p_type.script_path;
				break;
			case P::DataType::CLASS:
				out["name"] = p_type.class_type ? p_type.class_type->fqcn : String();
				break;
			case P::DataType::ENUM:
				out["name"] = String(p_type.native_type);
				out["enum"] = String(p_type.enum_type);
				if (p_type.class_type) {
					out["owner"] = p_type.class_type->fqcn;
				}
				break;
			default:
				break;
		}
		if (p_type.has_container_element_types()) {
			Array elements;
			for (const P::DataType &element : p_type.container_element_types) {
				elements.push_back(type_id(element));
			}
			out["elements"] = elements;
		}
		String key = JSON::stringify(out);
		if (const int *found = type_ids.getptr(key)) {
			return *found;
		}
		int id = types.size();
		types.push_back(out);
		type_ids.insert(key, id);
		return id;
	}

	Array expressions(const LocalVector<P::ExpressionNode *> &p_nodes) {
		Array out;
		for (const P::ExpressionNode *node : p_nodes) {
			out.push_back(expression(node));
		}
		return out;
	}

	Variant identifier(const P::IdentifierNode *p_node) {
		return p_node ? Variant(String(p_node->name)) : Variant();
	}

	Variant expression(const P::ExpressionNode *p_node) {
		if (!p_node) {
			return Variant();
		}
		Dictionary out;
		out["line"] = p_node->start_line;
		out["type"] = type_id(p_node->type_constraint);
		if (p_node->is_constant && p_node->type != P::Node::LITERAL && p_node->reduced_value.get_type() < Variant::OBJECT) {
			out["constant"] = value_of(p_node->reduced_value);
		}
		switch (p_node->type) {
			case P::Node::ARRAY:
				out["node"] = "array";
				out["elements"] = expressions(static_cast<const P::ArrayNode *>(p_node)->elements);
				break;
			case P::Node::ASSIGNMENT: {
				const P::AssignmentNode *n = static_cast<const P::AssignmentNode *>(p_node);
				static const char *ops[] = { "=", "+", "-", "*", "/", "%", "**", "<<", ">>", "&", "|", "^" };
				out["node"] = "assign";
				out["op"] = ops[n->operation];
				out["left"] = expression(n->assignee);
				out["right"] = expression(n->assigned_value);
			} break;
			case P::Node::AWAIT:
				out["node"] = "await";
				out["value"] = expression(static_cast<const P::AwaitNode *>(p_node)->to_await);
				break;
			case P::Node::BINARY_OPERATOR: {
				const P::BinaryOpNode *n = static_cast<const P::BinaryOpNode *>(p_node);
				static const char *ops[] = { "+", "-", "*", "/", "%", "**", "<<", ">>", "&", "|", "^", "and", "or", "in", "==", "!=", "<", "<=", ">", ">=" };
				out["node"] = "binary";
				out["op"] = ops[n->operation];
				out["left"] = expression(n->left_operand);
				out["right"] = expression(n->right_operand);
			} break;
			case P::Node::CALL: {
				const P::CallNode *n = static_cast<const P::CallNode *>(p_node);
				out["node"] = "call";
				out["name"] = String(n->function_name);
				out["callee"] = expression(n->callee);
				out["arguments"] = expressions(n->arguments);
				if (n->is_super) {
					out["super"] = true;
				}
				if (n->is_static) {
					out["static"] = true;
				}
			} break;
			case P::Node::CAST: {
				const P::CastNode *n = static_cast<const P::CastNode *>(p_node);
				out["node"] = "cast";
				out["value"] = expression(n->operand);
				out["target"] = type_id(n->cast_type->resolved_type);
			} break;
			case P::Node::DICTIONARY: {
				out["node"] = "dictionary";
				Array pairs;
				for (const P::DictionaryNode::Pair &pair : static_cast<const P::DictionaryNode *>(p_node)->elements) {
					Array item;
					item.push_back(expression(pair.key));
					item.push_back(expression(pair.value));
					pairs.push_back(item);
				}
				out["elements"] = pairs;
			} break;
			case P::Node::GET_NODE:
				out["node"] = "get_node";
				out["path"] = static_cast<const P::GetNodeNode *>(p_node)->full_path;
				break;
			case P::Node::IDENTIFIER: {
				const P::IdentifierNode *n = static_cast<const P::IdentifierNode *>(p_node);
				static const char *sources[] = { "", "parameter", "local", "local_constant", "iterator", "bind", "variable", "constant", "function", "signal", "class", "inherited", "static", "native_class" };
				out["node"] = "identifier";
				out["name"] = String(n->name);
				out["source"] = sources[n->source];
			} break;
			case P::Node::LAMBDA: {
				const P::LambdaNode *n = static_cast<const P::LambdaNode *>(p_node);
				out["node"] = "lambda";
				out["function"] = function(n->function);
				out["self"] = n->use_self;
				Array captures;
				for (const P::IdentifierNode *capture : n->captures) {
					captures.push_back(String(capture->name));
				}
				out["captures"] = captures;
			} break;
			case P::Node::LITERAL:
				out["node"] = "literal";
				out["value"] = value_of(static_cast<const P::LiteralNode *>(p_node)->value);
				break;
			case P::Node::PRELOAD:
				out["node"] = "preload";
				out["path"] = static_cast<const P::PreloadNode *>(p_node)->resolved_path;
				break;
			case P::Node::SELF:
				out["node"] = "self";
				break;
			case P::Node::SUBSCRIPT: {
				const P::SubscriptNode *n = static_cast<const P::SubscriptNode *>(p_node);
				out["node"] = n->is_attribute ? "attribute" : "index";
				out["base"] = expression(n->base);
				if (n->is_attribute) {
					out["name"] = identifier(n->attribute);
				} else {
					out["index"] = expression(n->index);
				}
			} break;
			case P::Node::TERNARY_OPERATOR: {
				const P::TernaryOpNode *n = static_cast<const P::TernaryOpNode *>(p_node);
				out["node"] = "ternary";
				out["condition"] = expression(n->condition);
				out["true"] = expression(n->true_expr);
				out["false"] = expression(n->false_expr);
			} break;
			case P::Node::TYPE_TEST: {
				const P::TypeTestNode *n = static_cast<const P::TypeTestNode *>(p_node);
				out["node"] = "is";
				out["value"] = expression(n->operand);
				out["target"] = type_id(n->test_datatype);
			} break;
			case P::Node::UNARY_OPERATOR: {
				const P::UnaryOpNode *n = static_cast<const P::UnaryOpNode *>(p_node);
				static const char *ops[] = { "+", "-", "~", "not" };
				out["node"] = "unary";
				out["op"] = ops[n->operation];
				out["value"] = expression(n->operand);
			} break;
			default:
				out["node"] = vformat("unknown_%d", p_node->type);
		}
		return out;
	}

	Array annotations(const P::Node *p_node) {
		Array out;
		for (const P::AnnotationNode *node : p_node->annotations) {
			Dictionary item;
			item["name"] = String(node->name);
			Array arguments;
			for (const Variant &argument : node->resolved_arguments) {
				arguments.push_back(value_of(argument));
			}
			item["arguments"] = arguments;
			out.push_back(item);
		}
		return out;
	}

	void assignable(const P::AssignableNode *p_node, Dictionary &r_out) {
		r_out["name"] = identifier(p_node->identifier);
		r_out["type"] = type_id(p_node->type_constraint);
		r_out["value"] = expression(p_node->initializer);
	}

	Array parameters(const LocalVector<P::ParameterNode *> &p_nodes) {
		Array out;
		for (const P::ParameterNode *node : p_nodes) {
			Dictionary item;
			assignable(node, item);
			out.push_back(item);
		}
		return out;
	}

	Variant function(const P::FunctionNode *p_node) {
		if (!p_node) {
			return Variant();
		}
		Dictionary out;
		out["node"] = "function";
		out["line"] = p_node->start_line;
		out["name"] = identifier(p_node->identifier);
		out["parameters"] = parameters(p_node->parameters);
		if (p_node->rest_parameter) {
			out["rest"] = identifier(p_node->rest_parameter->identifier);
		}
		out["type"] = type_id(p_node->return_type_constraint);
		out["typed"] = p_node->return_type != nullptr;
		out["static"] = p_node->is_static;
		out["coroutine"] = p_node->is_coroutine;
		out["abstract"] = p_node->is_abstract;
		out["body"] = suite(p_node->body);
		return out;
	}

	Dictionary variable(const P::VariableNode *p_node) {
		Dictionary out;
		out["node"] = "variable";
		assignable(p_node, out);
		out["static"] = p_node->is_static;
		out["assignments"] = p_node->assignments;
		out["onready"] = p_node->onready;
		out["exported"] = p_node->exported;
		if (p_node->exported) {
			out["hint"] = p_node->export_info.hint;
			out["hint_string"] = p_node->export_info.hint_string;
		}
		Array notes = annotations(p_node);
		if (!notes.is_empty()) {
			out["annotations"] = notes;
		}
		if (p_node->property == P::VariableNode::PROP_INLINE) {
			out["setter"] = function(p_node->setter);
			out["setter_parameter"] = identifier(p_node->setter_parameter);
			out["getter"] = function(p_node->getter);
		} else if (p_node->property == P::VariableNode::PROP_SETGET) {
			out["setter_name"] = identifier(p_node->setter_pointer);
			out["getter_name"] = identifier(p_node->getter_pointer);
		}
		return out;
	}

	Dictionary pattern(const P::PatternNode *p_node) {
		Dictionary out;
		switch (p_node->pattern_type) {
			case P::PatternNode::PT_LITERAL:
				out["pattern"] = "value";
				out["value"] = expression(p_node->literal);
				break;
			case P::PatternNode::PT_EXPRESSION:
				out["pattern"] = "value";
				out["value"] = expression(p_node->expression);
				break;
			case P::PatternNode::PT_BIND:
				out["pattern"] = "bind";
				out["name"] = identifier(p_node->bind);
				break;
			case P::PatternNode::PT_ARRAY: {
				out["pattern"] = "array";
				Array items;
				for (const P::PatternNode *item : p_node->array) {
					items.push_back(pattern(item));
				}
				out["elements"] = items;
				out["rest"] = p_node->rest_used;
			} break;
			case P::PatternNode::PT_DICTIONARY: {
				out["pattern"] = "dictionary";
				Array items;
				for (const P::PatternNode::Pair &pair : p_node->dictionary) {
					Array item;
					item.push_back(expression(pair.key));
					item.push_back(pair.value_pattern ? Variant(pattern(pair.value_pattern)) : Variant());
					items.push_back(item);
				}
				out["elements"] = items;
				out["rest"] = p_node->rest_used;
			} break;
			case P::PatternNode::PT_REST:
				out["pattern"] = "rest";
				break;
			case P::PatternNode::PT_WILDCARD:
				out["pattern"] = "any";
				break;
		}
		return out;
	}

	Dictionary statement(const P::Node *p_node) {
		Dictionary out;
		switch (p_node->type) {
			case P::Node::ASSERT: {
				const P::AssertNode *n = static_cast<const P::AssertNode *>(p_node);
				out["node"] = "assert";
				out["condition"] = expression(n->condition);
				out["message"] = expression(n->message);
			} break;
			case P::Node::BREAK:
				out["node"] = "break";
				break;
			case P::Node::BREAKPOINT:
			case P::Node::PASS:
				out["node"] = "pass";
				break;
			case P::Node::CONTINUE:
				out["node"] = "continue";
				break;
			case P::Node::CONSTANT:
				out["node"] = "constant";
				assignable(static_cast<const P::ConstantNode *>(p_node), out);
				break;
			case P::Node::VARIABLE:
				out = variable(static_cast<const P::VariableNode *>(p_node));
				break;
			case P::Node::FOR: {
				const P::ForNode *n = static_cast<const P::ForNode *>(p_node);
				out["node"] = "for";
				out["name"] = identifier(n->variable);
				out["type"] = type_id(n->variable->type_constraint);
				out["list"] = expression(n->list);
				out["body"] = suite(n->loop);
			} break;
			case P::Node::IF: {
				const P::IfNode *n = static_cast<const P::IfNode *>(p_node);
				out["node"] = "if";
				out["condition"] = expression(n->condition);
				out["true"] = suite(n->true_block);
				out["false"] = suite(n->false_block);
			} break;
			case P::Node::MATCH: {
				const P::MatchNode *n = static_cast<const P::MatchNode *>(p_node);
				out["node"] = "match";
				out["value"] = expression(n->test);
				Array branches;
				for (const P::MatchBranchNode *branch : n->branches) {
					Dictionary item;
					Array patterns;
					for (const P::PatternNode *item_pattern : branch->patterns) {
						patterns.push_back(pattern(item_pattern));
					}
					item["line"] = branch->start_line;
					item["patterns"] = patterns;
					item["guard"] = suite(branch->guard_body);
					item["body"] = suite(branch->block);
					branches.push_back(item);
				}
				out["branches"] = branches;
			} break;
			case P::Node::RETURN: {
				const P::ReturnNode *n = static_cast<const P::ReturnNode *>(p_node);
				out["node"] = "return";
				out["value"] = expression(n->return_value);
			} break;
			case P::Node::WHILE: {
				const P::WhileNode *n = static_cast<const P::WhileNode *>(p_node);
				out["node"] = "while";
				out["condition"] = expression(n->condition);
				out["body"] = suite(n->loop);
			} break;
			default:
				if (p_node->is_expression()) {
					out["node"] = "expression";
					out["value"] = expression(static_cast<const P::ExpressionNode *>(p_node));
				} else {
					out["node"] = vformat("unknown_%d", p_node->type);
				}
		}
		out["line"] = p_node->start_line;
		out["end"] = p_node->end_line;
		return out;
	}

	Variant suite(const P::SuiteNode *p_node) {
		if (!p_node) {
			return Variant();
		}
		Array out;
		for (const P::Node *node : p_node->statements) {
			out.push_back(statement(node));
		}
		return out;
	}

	Dictionary class_node(const P::ClassNode *p_class) {
		Dictionary out;
		out["node"] = "class";
		out["name"] = identifier(p_class->identifier);
		out["id"] = p_class->fqcn;
		out["base"] = type_id(p_class->base_type);
		out["abstract"] = p_class->is_abstract;
		out["line"] = p_class->start_line;
		Array members;
		for (const P::ClassNode::Member &member : p_class->members) {
			Dictionary item;
			switch (member.type) {
				case P::ClassNode::Member::CLASS:
					item = class_node(member.m_class);
					break;
				case P::ClassNode::Member::CONSTANT:
					item["node"] = "constant";
					assignable(member.constant, item);
					break;
				case P::ClassNode::Member::FUNCTION:
					item = function(member.function);
					break;
				case P::ClassNode::Member::SIGNAL:
					item["node"] = "signal";
					item["name"] = identifier(member.signal->identifier);
					item["parameters"] = parameters(member.signal->parameters);
					break;
				case P::ClassNode::Member::VARIABLE:
					item = variable(member.variable);
					break;
				case P::ClassNode::Member::ENUM: {
					item["node"] = "enum";
					item["name"] = identifier(member.m_enum->identifier);
					Array values;
					for (const P::EnumNode::Value &value : member.m_enum->values) {
						Array pair;
						pair.push_back(identifier(value.identifier));
						pair.push_back(value.value);
						values.push_back(pair);
					}
					item["values"] = values;
				} break;
				case P::ClassNode::Member::ENUM_VALUE:
					item["node"] = "enum_value";
					item["name"] = identifier(member.enum_value.identifier);
					item["value"] = member.enum_value.value;
					break;
				default:
					continue;
			}
			item["line"] = member.get_line();
			const P::Node *source = member.get_source_node();
			if (source) {
				item["end"] = source->end_line;
			}
			members.push_back(item);
		}
		out["members"] = members;
		return out;
	}

public:
	String dump(P *p_parser, const String &p_path) {
		Dictionary out;
		out["path"] = p_path;
		out["tool"] = p_parser->is_tool();
		out["class"] = class_node(p_parser->get_tree());
		Array comments;
		for (const KeyValue<int, GDScriptTokenizer::CommentData> &comment : p_parser->comment_data) {
			Array item;
			item.push_back(comment.key);
			item.push_back(comment.value.new_line);
			item.push_back(comment.value.comment);
			comments.push_back(item);
		}
		out["comments"] = comments;
		out["types"] = types;
		return JSON::stringify(out, "", false);
	}
};

} // namespace

String GDScriptAst::dump(const String &p_path) {
	Error error = OK;
	Ref<GDScriptParserRef> ref = GDScriptCache::get_parser(p_path, GDScriptParserRef::FULLY_SOLVED, error);
	ERR_FAIL_COND_V_MSG(error != OK || ref.is_null(), String(), vformat("GDScript does not analyze: %s", p_path));
	return Dumper().dump(ref->get_parser(), p_path);
}

void GDScriptAst::_bind_methods() {
	ClassDB::bind_static_method("GDScriptAst", D_METHOD("dump", "path"), &GDScriptAst::dump);
}

#endif // TOOLS_ENABLED
