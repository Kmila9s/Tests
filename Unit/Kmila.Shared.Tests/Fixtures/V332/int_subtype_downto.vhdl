
entity int_subtype_downto is
end entity;
architecture sim of int_subtype_downto is
  subtype small is integer range 15 downto 3;
begin
  process
    variable v : small;
  begin
    report "left=" & integer'image(v) & " right=" & integer'image(small'right) & " low=" & integer'image(small'low);
    wait;
  end process;
end architecture;
