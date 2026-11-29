-- G116: wait for a delay of 0 ns (run-time or static) resumes in the next delta cycle (LRM),
-- not one tick later, and a static `wait for 0 ns` does not end the process.
entity g116 is
end entity;

architecture sim of g116 is
  signal a, b : integer := 0;
begin
  process
    variable d : time := 0 ns;
  begin
    a <= 1;
    wait for d;
    b <= a + 1;
    wait for 3 ns;
    a <= 5;
    wait for d;
    b <= a;
    wait for 2 ns;
    a <= 7;
    wait for 0 ns;
    b <= a + 100;
    wait;
  end process;
end architecture;
