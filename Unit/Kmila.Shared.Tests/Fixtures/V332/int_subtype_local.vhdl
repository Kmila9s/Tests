
entity int_subtype_local is
end entity;
architecture sim of int_subtype_local is
  subtype small is integer range 3 to 15;
begin
  process
    variable v : small;
  begin
    report "left=" & integer'image(v) & " low=" & integer'image(small'low) & " high=" & integer'image(small'high);
    wait;
  end process;
end architecture;
